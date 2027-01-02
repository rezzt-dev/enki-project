using System;
using System.IO;
using System.Linq;
using System.Threading;
using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>La importación de muchos elementos: un solo aviso de cambio, un solo guardado por almacén y, si se
/// cancela o falla a mitad, el recuento de lo que sí quedó.</summary>
public sealed class ExternalImportBulkTests : IDisposable
{
    private readonly string _storage = Path.Combine(Path.GetTempPath(), "enki-bulk-" + Guid.NewGuid().ToString("N"));
    private readonly VaultService _vault;
    private readonly KanbanService _kanban;
    private readonly ReminderService _reminders;
    private readonly ExternalImportService _importer;

    public ExternalImportBulkTests()
    {
        _vault = new VaultService(new SettingsService(_storage));
        _vault.InitializeVault(Path.Combine(_storage, "vault"), seedWelcomeNote: false);
        _kanban = new KanbanService(_vault);
        _reminders = new ReminderService(_vault);
        _importer = new ExternalImportService(_vault, _kanban, _reminders);
    }

    public void Dispose()
    {
        if (Directory.Exists(_storage)) Directory.Delete(_storage, recursive: true);
    }

    private static ExternalImportService.Plan PlanWith(int notes, int tasks = 0, int events = 0) => new("Lote",
        Enumerable.Range(0, notes).Select(i => new ExternalImportService.Note($"nota {i}.md", $"# Nota {i}")).ToList(),
        Enumerable.Range(0, tasks).Select(i => new ExternalImportService.Task($"Tarea {i}", "", null, false, KanbanPriority.Medium)).ToList(),
        Enumerable.Range(0, events).Select(i => new ExternalImportService.CalendarEvent($"Evento {i}", "", DateTime.UtcNow.AddDays(i + 1), 30)).ToList(),
        []);

    private sealed class Callback(Action<int> action) : IProgress<int>
    {
        public void Report(int value) => action(value);
    }

    [Fact]
    public void Apply_AnnouncesOnceAndSavesEachStoreOnce()
    {
        var vaultChanges = 0;
        var boardSaves = 0;
        var reminderSaves = 0;
        _vault.ContentChanged += () => vaultChanges++;
        _kanban.BoardChanged += () => boardSaves++;
        _reminders.RemindersChanged += () => reminderSaves++;

        var result = _importer.Apply(PlanWith(60, tasks: 40, events: 30));

        Assert.Equal(new ExternalImportService.Result(60, 40, 30, 0), result);
        Assert.Equal(1, vaultChanges);
        Assert.Equal(1, boardSaves);
        Assert.Equal(1, reminderSaves);
        Assert.Equal(40, new KanbanService(_vault).AllColumns.SelectMany(c => c.Cards).Count(c => c.Title.StartsWith("Tarea ", StringComparison.Ordinal)));
        Assert.Equal("Evento 29", new ReminderService(_vault).ActiveReminders.First(r => r.IsImportedCalendarEvent).Title);
    }

    [Fact]
    public void ApplyFiles_WhenCancelled_KeepsWhatWasWrittenAndSaysHowMuch()
    {
        using var cancellation = new CancellationTokenSource();
        var plan = PlanWith(100);

        var ex = Assert.Throws<ExternalImportService.ImportInterruptedException>(() =>
            _importer.ApplyFiles(plan, new Callback(_ => cancellation.Cancel()), cancellation.Token));

        Assert.IsType<OperationCanceledException>(ex.InnerException);
        Assert.Equal(25, ex.Completed.Notes);
        Assert.Equal(25, _vault.GetAllNotesAcrossVault().Count);
        var report = _importer.WriteReport(plan, ex.Completed, interrupted: true);
        Assert.Equal(Path.Combine(_vault.VaultPath, "Importado de Lote"), Path.GetDirectoryName(report));
    }

    [Fact]
    public void ApplyFiles_StopsIfTheOpenVaultChanges()
    {
        var other = Path.Combine(_storage, "otro");
        Directory.CreateDirectory(other);
        var first = _vault.VaultPath;

        var ex = Assert.Throws<ExternalImportService.ImportInterruptedException>(() =>
            _importer.ApplyFiles(PlanWith(100), new Callback(_ => _vault.SetVaultPath(other))));

        Assert.Equal(25, ex.Completed.Notes);
        Assert.Empty(Directory.EnumerateFileSystemEntries(other, "*.md", SearchOption.AllDirectories));
        Assert.Equal(25, Directory.GetFiles(Path.Combine(first, "Importado de Lote"), "*.md").Length);
    }

    [Fact]
    public void CreateCards_WithARepeatedId_AddsNone()
    {
        var column = _kanban.DefaultBoard.Columns[0];
        var before = column.Cards.Count;
        KanbanCard Card(string id) => new() { Id = id, Title = id };

        Assert.Throws<ArgumentException>(() =>
            _kanban.CreateCards(_kanban.DefaultBoard.Id, [(column.Id, Card("una")), (column.Id, Card("una"))]));

        Assert.Equal(before, column.Cards.Count);
    }

    [Fact]
    public void ImportFile_OfABinary_DoesNotReadItAsANote()
    {
        var source = Path.Combine(_storage, "foto.png");
        File.WriteAllBytes(source, [0x89, 0x50, 0x4E, 0x47, 0, 1, 2]);

        var imported = _vault.ImportFile(source);

        Assert.Equal("foto", imported.Title);
        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(imported.FullPath));
    }
}
