using System;
using System.IO;
using System.Linq;
using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>FC-01: los fijados son referencias por vault, siguen a la nota cuando Enki la renombra o la
/// mueve y avisan una sola vez cuando el destino desaparece. Todo en un vault temporal.</summary>
public sealed class PinnedItemsServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-pinned-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private (VaultService Vault, VaultSettingsService Settings, PinnedItemsService Pinned) Create()
    {
        var settings = new SettingsService(Path.Combine(_root, "config"));
        var vault = new VaultService(settings);
        vault.InitializeVault(Path.Combine(_root, "vault"), seedWelcomeNote: false);
        var vaultSettings = new VaultSettingsService(vault);
        return (vault, vaultSettings, new PinnedItemsService(vault, vaultSettings));
    }

    [Fact]
    public void PinNote_StoresPortableRelativeReference_AndPersists()
    {
        var (vault, settings, pinned) = Create();
        var folder = VaultService.CreateFolder(vault.VaultPath, "Proyectos");
        var note = vault.CreateNote("Plan", folder.FullPath, "# Plan\n");

        pinned.ToggleNote(note.FullPath);

        var item = Assert.Single(pinned.Items);
        Assert.Equal(PinnedItemKind.Note, item.Kind);
        Assert.Equal("Proyectos/Plan.md", item.Target);
        Assert.True(pinned.IsNotePinned(note.FullPath));

        settings.Reload();
        Assert.Equal("Proyectos/Plan.md", Assert.Single(new PinnedItemsService(vault, settings).Items).Target);
    }

    [Fact]
    public void Toggle_TwiceUnpins_AndRaisesChanged()
    {
        var (_, _, pinned) = Create();
        var changes = 0;
        pinned.Changed += () => changes++;

        Assert.True(pinned.Toggle(PinnedItemKind.KanbanBoard, "board-1"));
        Assert.False(pinned.Toggle(PinnedItemKind.KanbanBoard, "board-1"));

        Assert.Empty(pinned.Items);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Pin_RejectsMoreThanMaximum()
    {
        var (_, _, pinned) = Create();
        for (var i = 0; i < PinnedItemsService.MaximumItems; i++) pinned.Pin(PinnedItemKind.Session, "s" + i);

        Assert.Throws<InvalidOperationException>(() => pinned.Pin(PinnedItemKind.Session, "extra"));
        Assert.Equal(PinnedItemsService.MaximumItems, pinned.Items.Count);
    }

    [Fact]
    public void RenameNote_KeepsPin()
    {
        var (vault, _, pinned) = Create();
        var note = vault.CreateNote("Borrador", vault.VaultPath, "# Borrador\n");
        pinned.ToggleNote(note.FullPath);

        var renamed = vault.RenameNote(note, "Definitivo");

        Assert.Equal("Definitivo.md", Assert.Single(pinned.Items).Target);
        Assert.True(pinned.IsNotePinned(renamed.FullPath));
    }

    [Fact]
    public void MoveNote_KeepsPin()
    {
        var (vault, _, pinned) = Create();
        var archive = VaultService.CreateFolder(vault.VaultPath, "Archivo");
        var note = vault.CreateNote("Acta", vault.VaultPath, "# Acta\n");
        pinned.ToggleNote(note.FullPath);

        vault.MoveNote(note, archive.FullPath);

        Assert.Equal("Archivo/Acta.md", Assert.Single(pinned.Items).Target);
    }

    [Fact]
    public void RenameFolder_RewritesPinsInsideIt()
    {
        var (vault, _, pinned) = Create();
        var folder = VaultService.CreateFolder(vault.VaultPath, "Viejo");
        var note = vault.CreateNote("Dentro", folder.FullPath, "# Dentro\n");
        pinned.ToggleNote(note.FullPath);

        vault.RenameManagedFolder(folder.FullPath, "Nuevo");

        Assert.Equal("Nuevo/Dentro.md", Assert.Single(pinned.Items).Target);
    }

    [Fact]
    public void Resolve_ReportsMissingOnce_AndRecoversWhenTargetReturns()
    {
        var (vault, _, pinned) = Create();
        var note = vault.CreateNote("Volátil", vault.VaultPath, "# Volátil\n");
        pinned.ToggleNote(note.FullPath);
        pinned.Pin(PinnedItemKind.KanbanBoard, "ya-no-existe");
        var backup = File.ReadAllText(note.FullPath);
        File.Delete(note.FullPath);

        var first = pinned.Resolve([], [], [], _ => true);
        Assert.All(first, r => Assert.Equal(PinnedItemState.Missing, r.State));
        Assert.Equal(2, pinned.TakeNewlyMissing(first).Count);
        Assert.Empty(pinned.TakeNewlyMissing(pinned.Resolve([], [], [], _ => true)));
        Assert.Equal(2, pinned.Items.Count);

        File.WriteAllText(note.FullPath, backup);
        var recovered = pinned.Resolve([], [], [], _ => true);
        Assert.Equal(PinnedItemState.Available, recovered.Single(r => r.Item.Kind == PinnedItemKind.Note).State);
        pinned.TakeNewlyMissing(recovered);
        Assert.False(pinned.Items.Single(i => i.Kind == PinnedItemKind.Note).MissingNotified);
    }

    [Fact]
    public void Resolve_UsesRealEntityNames()
    {
        var (vault, _, pinned) = Create();
        var kanban = new KanbanService(vault);
        var sessions = new SessionService(vault);
        var session = sessions.Create("Trabajo");
        var query = new NoteQuery { Name = "Pendientes", Tag = "todo" };
        pinned.Pin(PinnedItemKind.KanbanBoard, kanban.DefaultBoard.Id);
        pinned.Pin(PinnedItemKind.Session, session.Id);
        pinned.Pin(PinnedItemKind.SavedSearch, "pendientes");

        var resolved = pinned.Resolve(kanban.Boards, sessions.List(), [query], _ => true);

        Assert.Equal(kanban.DefaultBoard.Name, resolved[0].Title);
        Assert.Equal("Trabajo", resolved[1].Title);
        Assert.Equal("Pendientes", resolved[2].Title);
        Assert.All(resolved, r => Assert.Equal(PinnedItemState.Available, r.State));
        Assert.Equal(PinnedItemState.Locked, pinned.Resolve(kanban.Boards, sessions.List(), [query], _ => false)[1].State);
    }

    [Fact]
    public void TryGetNoteTarget_RejectsPathsOutsideVault()
    {
        var (_, _, pinned) = Create();

        Assert.Null(pinned.TryGetNoteTarget(Path.Combine(_root, "fuera.md")));
        Assert.Throws<ArgumentException>(() => pinned.ToggleNote(Path.Combine(_root, "fuera.md")));
    }

    [Fact]
    public void VaultSettings_Normalize_DropsBrokenEntries()
    {
        var settings = new VaultSettings { PinnedItems = [new PinnedItem { Target = " " }, new PinnedItem { Target = "a.md" }] };

        settings.Normalize();

        Assert.Equal("a.md", Assert.Single(settings.PinnedItems).Target);
    }
}
