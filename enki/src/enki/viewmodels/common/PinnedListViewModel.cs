using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Elementos fijados del vault (FC-01) tal como los enseñan el bloque del Dashboard y el panel de
/// carpetas de Notas: una sola instancia compartida por las dos superficies, que se vuelve a resolver cuando
/// cambia la lista, un tablero, las sesiones o el vault. Abrir delega en el shell, que es quien sabe navegar.</summary>
public sealed partial class PinnedListViewModel : ObservableObject
{
    private readonly PinnedItemsService _service;
    private readonly KanbanService _kanbanService;
    private readonly SessionService _sessionService;
    private readonly VaultSettingsService _vaultSettingsService;
    private readonly NotificationService? _notificationService;
    private readonly Action<ResolvedPinnedItem> _open;

    public ObservableCollection<PinnedEntryViewModel> Items { get; } = [];

    public bool HasItems => Items.Count > 0;

    /// <summary>Búsquedas globales guardadas (FC-08), para resolver las fijadas y enlazar su recuento. Las
    /// conecta el shell al componer.</summary>
    public SavedSearchListViewModel? SavedSearches
    {
        get => _savedSearches;
        set
        {
            if (_savedSearches is not null) _savedSearches.Changed -= Reload;
            _savedSearches = value;
            if (value is not null) value.Changed += Reload;
        }
    }

    private SavedSearchListViewModel? _savedSearches;

    public PinnedListViewModel(PinnedItemsService service, KanbanService kanbanService, SessionService sessionService,
        VaultSettingsService vaultSettingsService, NotificationService? notificationService, Action<ResolvedPinnedItem> open)
    {
        _service = service;
        _kanbanService = kanbanService;
        _sessionService = sessionService;
        _vaultSettingsService = vaultSettingsService;
        _notificationService = notificationService;
        _open = open;
        _service.Changed += Reload;
    }

    /// <summary>Resuelve de nuevo todas las referencias y avisa, una sola vez, de las que han dejado de
    /// existir. No lee el contenido de ninguna nota.</summary>
    public void Reload()
    {
        Items.Clear();
        if (_service.HasItems)
        {
            var sessions = SafeSessions();
            var resolved = _service.Resolve(_kanbanService.Boards, sessions, _vaultSettingsService.Settings.NoteQueries,
                _sessionService.IsUnlocked, _vaultSettingsService.Settings.SavedSearches);
            foreach (var entry in resolved)
                Items.Add(new PinnedEntryViewModel(entry) { Search = _savedSearches?.Find(entry.GlobalSearch?.Id) });
            WarnNewlyMissing(_service.TakeNewlyMissing(resolved));
        }
        OnPropertyChanged(nameof(HasItems));
    }

    public void RefreshLocalizedLabels() => Reload();

    private System.Collections.Generic.List<Session> SafeSessions()
    {
        try { return _sessionService.List(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Warning("No se pudieron leer las sesiones para resolver los elementos fijados", ex);
            return [];
        }
    }

    private void WarnNewlyMissing(System.Collections.Generic.IReadOnlyList<ResolvedPinnedItem> missing)
    {
        if (missing.Count == 0 || _notificationService is null) return;
        _notificationService.PushLocalized(
            LocalizedTextFormatter.Format("Notification_PinnedMissing_Title"),
            LocalizedTextFormatter.Format("Notification_PinnedMissing_Message", string.Join(", ", missing.Select(m => m.Title))),
            NotificationSeverity.Warning);
    }

    [RelayCommand]
    private void Open(PinnedEntryViewModel? entry)
    {
        if (entry is null) return;
        _open(entry.Resolved);
    }

    [RelayCommand]
    private void Unpin(PinnedEntryViewModel? entry)
    {
        if (entry is null) return;
        try
        {
            _service.Unpin(entry.Item.Kind, entry.Item.Target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException)
        {
            PinnedFailure.Notify(_notificationService, ex);
        }
    }
}
