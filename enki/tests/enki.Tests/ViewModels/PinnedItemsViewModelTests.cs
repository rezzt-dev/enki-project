using System;
using System.IO;
using System.Linq;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.ViewModels;

/// <summary>FC-01 en las pantallas: fijar desde Notas y Kanban, la lista compartida y su aviso único.</summary>
[Collection("LocalizationMutatingTests")]
public sealed class PinnedItemsViewModelTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-pinned-vm-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private sealed record Harness(VaultService Vault, VaultSettingsService Settings, SessionService Sessions,
        KanbanService Kanban, NotificationService Notifications, PinnedItemsService Service, PinnedListViewModel List);

    private Harness Create(Action<ResolvedPinnedItem>? open = null)
    {
        var settings = new SettingsService(Path.Combine(_root, "config"));
        var vault = new VaultService(settings);
        vault.InitializeVault(Path.Combine(_root, "vault"), seedWelcomeNote: false);
        var vaultSettings = new VaultSettingsService(vault);
        var sessions = new SessionService(vault);
        var kanban = new KanbanService(vault);
        var notifications = new NotificationService(settings, Path.Combine(_root, "notifications"));
        var service = new PinnedItemsService(vault, vaultSettings);
        var list = new PinnedListViewModel(service, kanban, sessions, vaultSettings, notifications, open ?? (_ => { }));
        return new Harness(vault, vaultSettings, sessions, kanban, notifications, service, list);
    }

    [Fact]
    public void Notes_TogglePinFromCard_UpdatesCardAndSharedList()
    {
        var h = Create();
        h.Vault.CreateNote("Ideas", h.Vault.VaultPath, "# Ideas\n");
        var notes = new NotesViewModel(h.Vault, h.Sessions, vaultSettingsService: h.Settings)
        {
            PinnedItems = h.Service,
            PinnedList = h.List
        };
        h.Service.Changed += notes.ApplyPinnedState;
        notes.Reload();
        var card = Assert.Single(notes.Notes);

        notes.TogglePinNoteCommand.Execute(card);

        Assert.True(card.IsPinned);
        var entry = Assert.Single(h.List.Items);
        Assert.Equal("Ideas", entry.Title);
        Assert.False(entry.IsMissing);

        h.List.UnpinCommand.Execute(entry);
        Assert.False(card.IsPinned);
        Assert.False(h.List.HasItems);
    }

    [Fact]
    public void Notes_PinSavedQuery_AndApplyItByName()
    {
        var h = Create();
        h.Settings.Settings.NoteQueries = [new NoteQuery { Name = "Trabajo", Tag = "work" }];
        var notes = new NotesViewModel(h.Vault, h.Sessions, vaultSettingsService: h.Settings) { PinnedItems = h.Service };
        notes.Reload();
        notes.SelectedQuery = notes.SavedQueries.Single();

        notes.TogglePinSelectedQueryCommand.Execute(null);

        Assert.True(notes.IsSelectedQueryPinned);
        notes.ClearQueryCommand.Execute(null);
        Assert.True(notes.ApplySavedQuery("trabajo"));
        Assert.Equal("Trabajo", notes.SelectedQuery?.Name);
        Assert.Equal("work", notes.QueryTag);
        Assert.False(notes.ApplySavedQuery("no existe"));
    }

    [Fact]
    public void Kanban_TogglePinBoard_MarksOption()
    {
        var h = Create();
        var settings = new SettingsService(Path.Combine(_root, "kanban-config"));
        var auth = new PolarAuthService(settings);
        var tasks = new PolarTaskService(Path.Combine(_root, "polar"));
        var sync = new PolarSyncService(auth, new SupabaseRestClient(auth), tasks, new ReminderService(Path.Combine(_root, "reminders")), settings);
        var kanban = new KanbanViewModel(h.Kanban, auth, new PolarTaskManagementViewModel(tasks, sync)) { PinnedItems = h.Service };
        h.Service.Changed += kanban.RefreshPinnedState;
        kanban.Reload();

        kanban.TogglePinBoardCommand.Execute(kanban.BoardOptions.First());

        Assert.True(kanban.BoardOptions.First().IsPinned);
        Assert.Equal(PinnedItemKind.KanbanBoard, Assert.Single(h.Service.Items).Kind);
    }

    [Fact]
    public void List_WarnsOnceAboutMissingTargets_AndOpenDelegatesToShell()
    {
        ResolvedPinnedItem? opened = null;
        var h = Create(item => opened = item);
        var note = h.Vault.CreateNote("Efímera", h.Vault.VaultPath, "# Efímera\n");
        h.Service.ToggleNote(note.FullPath);
        File.Delete(note.FullPath);
        var before = h.Notifications.Notifications.Count;

        h.List.Reload();
        h.List.Reload();

        Assert.True(Assert.Single(h.List.Items).IsMissing);
        Assert.Equal(before + 1, h.Notifications.Notifications.Count);
        h.List.OpenCommand.Execute(h.List.Items[0]);
        Assert.Equal(PinnedItemState.Missing, opened?.State);
    }

    [Fact]
    public void FullList_NotifiesInsteadOfThrowing()
    {
        var h = Create();
        for (var i = 0; i < PinnedItemsService.MaximumItems; i++) h.Service.Pin(PinnedItemKind.Session, "s" + i);
        var before = h.Notifications.Notifications.Count;

        Assert.False(PinnedFailure.TryToggle(h.Service, h.Notifications, PinnedItemKind.Session, "otra"));

        Assert.Equal(before + 1, h.Notifications.Notifications.Count);
        Assert.Equal(NotificationSeverity.Warning, h.Notifications.Notifications[0].Severity);
    }
}
