using System;
using System.IO;
using System.Linq;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.ViewModels;

/// <summary>FC-03 en el formulario de captura: vista previa obligatoria, elementos ignorables, destino
/// recordatorio con fecha exigida y la captura por línea de comandos sin interpretar.</summary>
[Collection("LocalizationMutatingTests")]
public sealed class QuickCapturePreviewTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-quick-capture-preview-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private (QuickCaptureViewModel ViewModel, KanbanService Kanban, ReminderService Reminders, VaultSettingsService Settings,
        SettingsService AppSettings) Create(Action<AppSettings>? configure = null)
    {
        var settings = new SettingsService(Path.Combine(_root, "config"));
        var vault = new VaultService(settings);
        vault.InitializeVault(Path.Combine(_root, "vault"), seedWelcomeNote: false);
        configure?.Invoke(settings.Settings);
        var kanban = new KanbanService(vault);
        var reminders = new ReminderService(Path.Combine(_root, "reminders"));
        var vaultSettings = new VaultSettingsService(vault);
        var notifications = new NotificationService(settings, Path.Combine(_root, "notifications"));
        var vm = new QuickCaptureViewModel(new QuickCaptureService(vault, kanban, reminders), vault, kanban,
            vaultSettings, settings, notifications)
        {
            Clock = () => new DateTime(2026, 12, 1, 8, 0, 0)
        };
        return (vm, kanban, reminders, vaultSettings, settings);
    }

    [Fact]
    public void Draft_ShowsChipsForRecognizedItems()
    {
        var (vm, _, _, _, _) = Create();

        vm.Draft = "dentista mañana 10h !alta #salud";

        Assert.True(vm.HasPreviewChips);
        Assert.Equal(["date", "time", "priority", "tag:salud"], vm.PreviewChips.Select(c => c.Key));
        Assert.Equal("dentista", vm.Preview.Title);
        Assert.Contains("dentista", vm.PreviewTitleLabel);
    }

    [Fact]
    public void TogglingAChip_IgnoresItAndBringsTextBack()
    {
        var (vm, _, _, _, _) = Create();
        vm.Draft = "dentista mañana #salud";

        vm.TogglePreviewChipCommand.Execute(vm.PreviewChips.Single(c => c.Key == "tag:salud"));

        Assert.Empty(vm.Preview.Tags);
        Assert.Equal("dentista #salud", vm.Preview.Title);
        Assert.True(vm.PreviewChips.Single(c => c.Key == "tag:salud").IsIgnored);

        vm.TogglePreviewChipCommand.Execute(vm.PreviewChips.Single(c => c.Key == "tag:salud"));
        Assert.Equal(["salud"], vm.Preview.Tags);
    }

    [Fact]
    public void Disabled_SavesExactlyWhatWasTyped_WithoutPreviewOrReminderDestination()
    {
        var (vm, kanban, _, _, _) = Create(s => s.QuickCaptureNaturalLanguageEnabled = false);

        Assert.False(vm.ParseNaturalLanguage);
        Assert.DoesNotContain(vm.Destinations, d => d.Value == QuickCaptureDestination.Reminder);
        vm.SelectedDestination = vm.Destinations.Single(d => d.Value == QuickCaptureDestination.KanbanCard);
        vm.Draft = "preparar demo mañana !baja #trabajo";

        Assert.False(vm.HasPreviewChips);
        Assert.False(vm.HasPreviewContent);
        vm.SubmitCommand.Execute(null);

        var card = Assert.Single(kanban.AllColumns.SelectMany(c => c.Cards), c => c.Title.StartsWith("preparar demo", StringComparison.Ordinal));
        Assert.Equal("preparar demo mañana !baja #trabajo", card.Title);
        Assert.Equal(KanbanPriority.Medium, card.Priority);
        Assert.Null(card.DueDateUtc);
        Assert.Empty(card.Tags);
    }

    [Fact]
    public void DatesDisabled_KeepsPriorityAndTags_AndHidesReminderDestination()
    {
        var (vm, _, _, _, _) = Create(s => s.QuickCaptureParseDates = false);

        vm.Draft = "dentista mañana 10h !alta #salud";

        Assert.Equal(["priority", "tag:salud"], vm.PreviewChips.Select(c => c.Key));
        Assert.Equal("dentista mañana 10h", vm.Preview.Title);
        Assert.Null(vm.Preview.Date);
        Assert.DoesNotContain(vm.Destinations, d => d.Value == QuickCaptureDestination.Reminder);
    }

    [Fact]
    public void ChangingSettings_ReinterpretsDraft_AndRestoresRememberedReminderDestination()
    {
        var (vm, _, _, vaultSettings, appSettings) = Create();
        vm.SelectedDestination = vm.Destinations.Single(d => d.Value == QuickCaptureDestination.Reminder);
        vm.Draft = "dentista mañana #salud";
        Assert.True(vm.HasPreviewChips);

        appSettings.Settings.QuickCaptureNaturalLanguageEnabled = false;
        appSettings.Save();

        Assert.False(vm.HasPreviewChips);
        Assert.Equal("dentista mañana #salud", vm.Preview.Title);
        Assert.Equal(QuickCaptureDestination.InboxNote, vm.SelectedDestination?.Value);
        Assert.False(vm.ShowReminderNeedsDate);
        Assert.True(vm.SubmitCommand.CanExecute(null));
        // La sustitución no pisa lo que el usuario eligió: al volver a activarlo reaparece.
        Assert.Equal(QuickCaptureDestination.Reminder, vaultSettings.Settings.QuickCaptureDestination);

        appSettings.Settings.QuickCaptureNaturalLanguageEnabled = true;
        appSettings.Save();

        Assert.Equal(QuickCaptureDestination.Reminder, vm.SelectedDestination?.Value);
        Assert.Equal(["date", "tag:salud"], vm.PreviewChips.Select(c => c.Key));
        Assert.Equal("dentista mañana #salud", vm.Draft);
    }

    [Fact]
    public void ReminderDestination_RequiresDate_ThenSchedules()
    {
        var (vm, _, reminders, _, _) = Create();
        vm.SelectedDestination = vm.Destinations.Single(d => d.Value == QuickCaptureDestination.Reminder);

        vm.Draft = "pagar el seguro";
        Assert.True(vm.ShowReminderNeedsDate);
        Assert.False(vm.SubmitCommand.CanExecute(null));

        vm.Draft = "pagar el seguro el viernes 18:30 #casa";
        Assert.False(vm.ShowReminderNeedsDate);
        Assert.True(vm.ShowReminderDropsDetails);
        vm.SubmitCommand.Execute(null);

        var reminder = Assert.Single(reminders.ActiveReminders);
        Assert.Equal("pagar el seguro", reminder.Title);
        Assert.Equal(new DateTime(2026, 12, 4, 18, 30, 0), reminder.NotifyAtUtc.ToLocalTime());
        Assert.Equal(string.Empty, vm.Draft);
    }

    [Fact]
    public void Submit_ToKanban_AppliesInterpretedDetails()
    {
        var (vm, kanban, _, _, _) = Create();
        vm.SelectedDestination = vm.Destinations.Single(d => d.Value == QuickCaptureDestination.KanbanCard);
        vm.Draft = "preparar demo 2026-12-15 !baja #trabajo";

        vm.SubmitCommand.Execute(null);

        var card = Assert.Single(kanban.AllColumns.SelectMany(c => c.Cards), c => c.Title == "preparar demo");
        Assert.Equal(KanbanPriority.Low, card.Priority);
        Assert.Equal(["trabajo"], card.Tags);
        Assert.Equal(new DateTime(2026, 12, 15), card.DueDateUtc!.Value.ToLocalTime());
    }

    [Fact]
    public void ExternalCapture_WithReminderPreference_FallsBackToInboxUninterpreted()
    {
        var (vm, _, reminders, settings, _) = Create();
        settings.Settings.QuickCaptureDestination = QuickCaptureDestination.Reminder;

        Assert.True(vm.TryCaptureExternal("llamar mañana"));

        Assert.Empty(reminders.ActiveReminders);
        Assert.True(File.Exists(Path.Combine(_root, "vault", "Inbox", "llamar mañana.md")));
    }
}
