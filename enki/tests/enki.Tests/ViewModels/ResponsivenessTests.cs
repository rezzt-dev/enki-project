using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using enki.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.ViewModels;

/// <summary>Lo que ya no bloquea la interfaz: búsquedas y enlaces en segundo plano, y guardados que solo tocan
/// la tarjeta de su nota.</summary>
public sealed class ResponsivenessTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly string _vaultDir;
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;
    private readonly PumpedContext _ui = new();
    private readonly SettingsService _settings;
    private readonly VaultService _vault;

    public ResponsivenessTests()
    {
        _vaultDir = Path.Combine(_tempDir, "vault");
        Directory.CreateDirectory(_vaultDir);
        _settings = new SettingsService(_tempDir);
        _vault = new VaultService(_settings);
        _vault.SetVaultPath(_vaultDir);
        // Las continuaciones esperan a que la prueba las ejecute, como en el hilo de interfaz.
        SynchronizationContext.SetSynchronizationContext(_ui);
    }

    public void Dispose()
    {
        SynchronizationContext.SetSynchronizationContext(_previousContext);
        _ui.Dispose();
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
    }

    private string Write(string name, string content, int hoursAgo = 0)
    {
        var path = Path.Combine(_vaultDir, name + ".md");
        File.WriteAllText(path, content);
        if (hoursAgo > 0) File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-hoursAgo));
        return path;
    }

    private NotesViewModel CreateNotes() => new(_vault, new SessionService(_vault), settingsService: _settings);

    [Fact]
    public void NoteLinkIndex_ResolvesLikeWikiLinkParser()
    {
        Directory.CreateDirectory(Path.Combine(_vaultDir, "sub"));
        Write("Uno", "# Titulado");
        Write("Dos", "# Repetido");
        Write("Tres", "# Repetido");
        Write("sub/Uno", "# Otro");
        Write("Cuatro", "# dos");
        var notes = _vault.GetAllNotesRecursive(_vaultDir);
        var index = new NoteLinkIndex(notes);

        foreach (var target in new[] { "Uno", "uno", "Dos", "Titulado", "Repetido", "Otro", "Cuatro", "No existe" })
        {
            var expected = WikiLinkParser.ResolveTargetWithStatus(notes, target);
            var actual = index.ResolveWithStatus(target);
            Assert.Equal(expected.Status, actual.Status);
            Assert.Equal(expected.Note?.FullPath, actual.Note?.FullPath);
        }
    }

    [Fact]
    public void ContentReadWhileTheCacheIsPurged_IsNotCached()
    {
        var info = new FileInfo(Write("Privada", "secreto"));
        var cache = new VaultNoteCache();

        cache.GetOrRead(info, file =>
        {
            cache.Clear();
            return (new enki.Models.NoteFile { FullPath = file.FullName, Title = "Privada" }, "secreto");
        });

        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void RestoredTabThatIsNotActive_DoesNotScanTheVault_UntilItsPanelIsOnScreen()
    {
        var target = _vault.GetNote(Write("Objetivo", "# Objetivo"))!;
        Write("Enlazadora", "Ver [[Objetivo]].");

        var editor = new EditorViewModel(_vault, target, () => { }, () => { }, linksOnDemand: true);

        Assert.True(editor.PendingLinks.IsCompleted);
        Assert.Null(editor.LinkScope);

        editor.IsSidePanelVisible = true;
        editor.ActiveSidePanelTab = "Backlinks";
        editor.IsActive = true;
        _ui.RunUntil(editor.PendingLinks);

        Assert.NotNull(editor.LinkScope);
        Assert.Single(editor.Backlinks.Items);
    }

    [Fact]
    public void Save_UpdatesOnlyTheCardOfThatNote_AndMovesItFirst()
    {
        var older = Write("Antigua", "# Antigua", hoursAgo: 2);
        Write("Reciente", "# Reciente", hoursAgo: 1);
        var notes = CreateNotes();
        var recentCard = notes.Notes[0];
        var olderCard = notes.Notes[1];
        notes.OpenNote(_vault.GetNote(older)!);

        notes.ActiveEditor!.Save("---\ntags: [nueva]\n---\n\n# Antigua\n\nTexto añadido.");

        // Comparadas como booleanos: si fallan, xUnit intenta imprimir el grafo de cada tarjeta.
        Assert.True(ReferenceEquals(olderCard, notes.Notes[0]), "La nota guardada conserva su tarjeta y pasa a la primera.");
        Assert.True(ReferenceEquals(recentCard, notes.Notes[1]), "La otra tarjeta no se vuelve a crear.");
        Assert.True(ReferenceEquals(olderCard, notes.BrowserItems[0]), "La rejilla sigue el mismo orden.");
        Assert.True(olderCard.Note.Preview.Contains("Texto añadido", StringComparison.Ordinal), olderCard.Note.Preview);
        var tags = notes.TagFilter.Items.Select(item => item.Tag).ToList();
        Assert.True(tags.Contains("nueva"), "Etiquetas: " + string.Join(", ", tags));
        _ui.RunUntil(notes.ActiveEditor!.PendingLinks);
    }

    [Fact]
    public void Editing_IsDirtyOnlyWhileTheDocumentDiffersFromWhatWasSaved()
    {
        var note = _vault.GetNote(Write("Nota", "abc"))!;
        var editor = new EditorViewModel(_vault, note, () => { }, () => { }, linksOnDemand: true);

        editor.Document.Insert(3, "d");
        editor.OnDocumentChanged();
        Assert.True(editor.IsDirty);

        editor.Document.UndoStack.Undo();
        editor.OnDocumentChanged();
        Assert.False(editor.IsDirty);

        // Misma longitud y distinto texto.
        editor.Document.Replace(0, 1, "z");
        editor.OnDocumentChanged();
        Assert.True(editor.IsDirty);

        editor.FlushPendingSave();
        Assert.False(editor.IsDirty);
        Assert.Equal("zbc", _vault.ReadContent(note));
    }

    [Fact]
    public void NewSearch_KeepsPreviousResultsOnScreen_AndOnlyTheLatestOneWins()
    {
        Write("Primera", "contiene alfa");
        Write("Segunda", "contiene beta");
        var notes = CreateNotes();
        notes.SearchText = "alfa";
        notes.Reload();
        _ui.RunUntil(notes.PendingReload);
        Assert.Equal("Primera", Assert.Single(notes.Notes).Title);

        notes.SearchText = "contiene";
        notes.Reload();
        var superseded = notes.PendingReload;
        notes.SearchText = "beta";
        notes.Reload();
        Assert.Equal("Primera", Assert.Single(notes.Notes).Title);

        _ui.RunUntil(superseded);
        _ui.RunUntil(notes.PendingReload);
        Assert.Equal("Segunda", Assert.Single(notes.Notes).Title);
    }

    [Fact]
    public void QuickSwitcher_EnterWhileSearching_OpensTheResultOfWhatWasTyped()
    {
        Write("Uno", "# Uno", hoursAgo: 1);
        Write("Dos", "# Dos", hoursAgo: 2);
        string? opened = null;
        var switcher = new QuickSwitcherViewModel(_vault, new NoteSearchService(_vault), note => opened = note.Title);
        switcher.IsOpen = true;
        _ui.RunUntil(switcher.PendingSearch);

        switcher.SearchText = "Dos";
        switcher.OpenSelectedCommand.Execute(null);
        Assert.Null(opened);

        _ui.RunUntil(switcher.PendingSearch);
        Assert.Equal("Dos", opened);
        Assert.False(switcher.IsOpen);
        Assert.Empty(switcher.Results);
    }

    private sealed class PumpedContext : SynchronizationContext, IDisposable
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = [];

        public override void Post(SendOrPostCallback d, object? state)
        {
            if (!_queue.IsAddingCompleted) _queue.Add((d, state));
        }

        public void RunUntil(Task task)
        {
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (!task.IsCompleted)
            {
                Assert.True(DateTime.UtcNow < deadline, "La tarea no terminó.");
                if (_queue.TryTake(out var work, millisecondsTimeout: 10)) work.Callback(work.State);
            }
        }

        public void Dispose() => _queue.CompleteAdding();
    }
}
