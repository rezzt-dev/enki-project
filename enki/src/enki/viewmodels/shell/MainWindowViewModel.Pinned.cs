using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using enki.Localization;
using enki.Models;
using enki.Services;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Elementos fijados (FC-01) y «nota al azar» (FC-02) en el shell: composición de la lista
/// compartida, navegación a cada tipo de elemento y sus comandos de la paleta. En su propio archivo parcial,
/// como el resto de piezas transversales del shell.</summary>
public sealed partial class MainWindowViewModel
{
    private readonly PinnedItemsService _pinnedItemsService;

    /// <summary>Lista de fijados compartida por el Dashboard y el panel de carpetas de Notas.</summary>
    public PinnedListViewModel? Pinned { get; private set; }

    /// <summary>Se llama una vez construidas las páginas: les da la lista compartida y el servicio, y la
    /// mantiene al día cuando cambian los tableros (un tablero renombrado o borrado).</summary>
    private void InitializePinned()
    {
        Pinned = new PinnedListViewModel(_pinnedItemsService, _kanbanService, _sessionService, _vaultSettingsService,
            _notificationService, OpenPinnedItem);
        InitializeSavedSearches();
        Pinned.SavedSearches = SavedSearches;
        Notes!.PinnedItems = _pinnedItemsService;
        Notes.PinnedList = Pinned;
        Kanban!.PinnedItems = _pinnedItemsService;
        Dashboard!.Pinned = Pinned;
        Dashboard.DailyNoteTemplateProvider = () => _noteTemplateService.FindTemplate(_vaultSettingsService.Settings.DailyNoteTemplate);
        QuickSwitcher.IsPinnedNote = _pinnedItemsService.IsNotePinned;
        _kanbanService.BoardChanged += () => Pinned.Reload();
        _pinnedItemsService.Changed += () =>
        {
            Notes.ApplyPinnedState();
            Kanban.RefreshPinnedState();
        };
        Pinned.Reload();
        OnPropertyChanged(nameof(Pinned));
    }

    /// <summary>Abre un elemento fijado por el mismo camino que su página: una nota como desde el selector
    /// rápido, una sesión como desde el grafo, un tablero como desde su selector y una vista guardada
    /// aplicándola en Notas. Lo que ya no existe no navega: se explica y se ofrece quitarlo.</summary>
    private void OpenPinnedItem(ResolvedPinnedItem pinned)
    {
        if (pinned.State == PinnedItemState.Missing)
        {
            _notificationService.PushLocalized(
                LocalizedTextFormatter.Format("Notification_PinnedMissing_Title"),
                LocalizedTextFormatter.Format("Notification_PinnedMissing_Message", pinned.Title),
                NotificationSeverity.Warning);
            return;
        }

        switch (pinned.Item.Kind)
        {
            case PinnedItemKind.Note when pinned.State == PinnedItemState.Locked:
                OpenSessionInNotes(pinned.Session, null);
                break;
            // Notes.OpenNote ya sitúa el selector en la sesión de la nota, como al abrirla desde Ctrl+P.
            case PinnedItemKind.Note when pinned.NotePath is { } path && _vaultService.GetNote(path) is { } note:
                OpenNoteFromQuickSwitcher(note);
                break;
            case PinnedItemKind.Session:
                OpenSessionInNotes(pinned.Session, null);
                break;
            case PinnedItemKind.KanbanBoard when pinned.Board is { } board:
                Navigate(AppPage.Kanban);
                Kanban?.OpenBoardById(board.Id);
                break;
            // La vista guardada se aplica al ámbito que esté abierto en Notas, igual que desde su selector.
            case PinnedItemKind.SavedSearch:
                Navigate(AppPage.Notes);
                Notes?.ApplySavedQuery(pinned.Item.Target);
                break;
            // La búsqueda global guardada (FC-08) se abre en su popup, con los criterios aplicados.
            case PinnedItemKind.GlobalSearch when pinned.GlobalSearch is { } search:
                GlobalSearch.ApplySavedSearch(search);
                break;
            default:
                Pinned?.Reload();
                break;
        }
    }

    /// <summary>Comandos de la paleta: abrir cada elemento fijado, fijar la nota activa y abrir una nota al
    /// azar con los filtros del vault.</summary>
    private void AddPinnedCommandPaletteItems(List<CommandPaletteItem> items)
    {
        if (Pinned is { } pinned)
        {
            foreach (var entry in pinned.Items.Where(e => !e.IsMissing))
            {
                var resolved = entry.Resolved;
                items.Add(new CommandPaletteItem(
                    string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["CommandPalette_Action_OpenPinnedFormat"], entry.Title),
                    MaterialIconKind.PinOutline, () => OpenPinnedItem(resolved)));
            }
        }

        if (NotesPanelEnabled && Notes?.ActiveEditor?.Note is { } activeNote)
        {
            var isPinned = _pinnedItemsService.IsNotePinned(activeNote.FullPath);
            items.Add(new CommandPaletteItem(
                LocalizationService.Instance[isPinned ? "CommandPalette_Action_UnpinActiveNote" : "CommandPalette_Action_PinActiveNote"],
                isPinned ? MaterialIconKind.PinOffOutline : MaterialIconKind.PinOutline,
                () => Notes.TogglePinNoteCommand.Execute(activeNote)));
        }

        if (NotesPanelEnabled && Notes is not null)
            items.Add(new CommandPaletteItem(LocalizationService.Instance["CommandPalette_Action_OpenRandomNote"],
                MaterialIconKind.ShuffleVariant, OpenRandomNote));
    }

    /// <summary>«Abrir una nota al azar» de la paleta: a diferencia del bloque del Dashboard, que mantiene la
    /// misma nota todo el día, aquí cada vez sale otra. Respeta los mismos filtros del vault.</summary>
    private void OpenRandomNote()
    {
        var settings = _vaultSettingsService.Settings;
        var pool = settings.RediscoverIncludeSessions
            ? _vaultService.GetAllNotesAcrossVault()
            : _vaultService.GetAllNotesRecursive(_vaultService.VaultPath);
        var template = _noteTemplateService.FindTemplate(settings.DailyNoteTemplate);
        var candidates = NoteRediscovery.ApplyFilter(pool, new RediscoveryFilter(settings.RediscoverTag, settings.RediscoverMinAgeDays),
            DateOnly.FromDateTime(DateTime.Today), template);
        if (NoteRediscovery.PickRandom(candidates, Random.Shared.Next()) is not { } note)
        {
            _notificationService.PushLocalized(
                LocalizedTextFormatter.Format("Notification_RandomNoteEmpty_Title"),
                LocalizedTextFormatter.Format("Notification_RandomNoteEmpty_Message"),
                NotificationSeverity.Info);
            return;
        }
        OpenNoteFromDashboard(note);
    }
}
