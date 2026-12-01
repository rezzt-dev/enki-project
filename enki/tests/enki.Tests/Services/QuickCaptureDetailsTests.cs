using System;
using System.Globalization;
using System.IO;
using System.Linq;
using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>FC-03: lo que entiende el intérprete se aplica a la entidad real que crea la captura, y el
/// recordatorio es un destino más. Vault y almacenes en una carpeta temporal propia.</summary>
public sealed class QuickCaptureDetailsTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Local);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-quick-capture-details-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private (VaultService Vault, KanbanService Kanban, ReminderService Reminders, QuickCaptureService Capture) CreateServices()
    {
        var settings = new SettingsService(Path.Combine(_root, "config"));
        var vault = new VaultService(settings);
        vault.InitializeVault(Path.Combine(_root, "vault"), seedWelcomeNote: false);
        var kanban = new KanbanService(vault);
        var reminders = new ReminderService(Path.Combine(_root, "reminders"));
        return (vault, kanban, reminders, new QuickCaptureService(vault, kanban, reminders));
    }

    private static CaptureParseResult Parse(string text) =>
        NaturalLanguageCaptureParser.Parse(text, Now, new CultureInfo("es-ES"));

    [Fact]
    public void Card_ReceivesDueDatePriorityAndTags()
    {
        var (_, kanban, _, service) = CreateServices();
        const string text = "llamar al dentista mañana 10h !alta #salud\ntraer la tarjeta";

        var result = service.Capture(text, QuickCaptureDestination.KanbanCard, details: Parse(text));

        var card = kanban.AllColumns.SelectMany(c => c.Cards).Single(c => c.Id == result.CardId);
        Assert.Equal("llamar al dentista", card.Title);
        Assert.Equal("traer la tarjeta", card.Description);
        Assert.Equal(KanbanPriority.High, card.Priority);
        Assert.Equal(["salud"], card.Tags);
        Assert.Equal(new DateTime(2026, 12, 2, 10, 0, 0), card.DueDateUtc!.Value.ToLocalTime());
    }

    [Fact]
    public void Card_WithoutDetails_KeepsDefaults()
    {
        var (kanbanVault, kanban, _, service) = CreateServices();
        _ = kanbanVault;

        var result = service.Capture("tarea mañana !alta", QuickCaptureDestination.KanbanCard);

        var card = kanban.AllColumns.SelectMany(c => c.Cards).Single(c => c.Id == result.CardId);
        Assert.Equal("tarea mañana !alta", card.Title);
        Assert.Equal(KanbanPriority.Medium, card.Priority);
        Assert.Null(card.DueDateUtc);
    }

    [Fact]
    public void Note_WritesTagsDueAndPriorityToFrontMatter()
    {
        var (_, _, _, service) = CreateServices();
        const string text = "preparar viaje el 15 de marzo !baja #viajes";

        var result = service.Capture(text, QuickCaptureDestination.InboxNote, details: Parse(text));

        var content = File.ReadAllText(result.Path!);
        Assert.Equal(["viajes"], NoteTagHelper.ExtractTags(content));
        var properties = NotePropertyHelper.Extract(content);
        Assert.Equal("2027-03-15", properties["due"]);
        Assert.Equal("low", properties["priority"]);
        Assert.Contains("# preparar viaje", content);
    }

    [Fact]
    public void Reminder_IsScheduledAtParsedMoment()
    {
        var (_, _, reminders, service) = CreateServices();
        const string text = "revisar la caldera el viernes a las 7 de la tarde";

        var result = service.Capture(text, QuickCaptureDestination.Reminder, details: Parse(text));

        var reminder = reminders.ActiveReminders.Single(r => r.Id == result.ReminderId);
        Assert.Equal("revisar la caldera", reminder.Title);
        Assert.Equal(new DateTime(2026, 12, 4, 19, 0, 0), reminder.NotifyAtUtc.ToLocalTime());
        Assert.Equal(QuickCaptureService.ReminderIcon, reminder.Icon);
    }

    [Fact]
    public void Reminder_WithDateOnly_UsesDefaultTime()
    {
        var (_, _, reminders, service) = CreateServices();
        const string text = "renovar el DNI pasado mañana";

        var result = service.Capture(text, QuickCaptureDestination.Reminder, details: Parse(text));

        var reminder = reminders.ActiveReminders.Single(r => r.Id == result.ReminderId);
        Assert.Equal(new DateTime(2026, 12, 3, 9, 0, 0), reminder.NotifyAtUtc.ToLocalTime());
    }

    [Fact]
    public void Reminder_WithoutDate_IsRejectedAndCreatesNothing()
    {
        var (_, _, reminders, service) = CreateServices();

        Assert.Throws<ArgumentException>(() =>
            service.Capture("sin fecha", QuickCaptureDestination.Reminder, details: Parse("sin fecha")));
        Assert.Empty(reminders.ActiveReminders);
    }

    [Fact]
    public void Reminder_IsUnavailableWithoutService()
    {
        var settings = new SettingsService(Path.Combine(_root, "config"));
        var vault = new VaultService(settings);
        vault.InitializeVault(Path.Combine(_root, "vault"), seedWelcomeNote: false);
        var service = new QuickCaptureService(vault, new KanbanService(vault));

        Assert.False(service.SupportsReminders);
        Assert.Throws<InvalidOperationException>(() =>
            service.Capture("x mañana", QuickCaptureDestination.Reminder, details: Parse("x mañana")));
    }
}
