using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Elementos fijados (FC-01) desde la página de Notas: fijar notas desde su menú contextual, la
/// sesión elegida en el selector y la vista guardada activa, y aplicar una vista guardada al abrirla desde
/// un acceso fijado. La lista que se pinta en el panel de carpetas es la compartida del shell.</summary>
public sealed partial class NotesViewModel
{
    private PinnedItemsService? _pinnedItems;

    /// <summary>Servicio de fijados; lo asigna la composición del shell. Sin él (tests aislados) las
    /// acciones de fijar no se ofrecen.</summary>
    public PinnedItemsService? PinnedItems
    {
        get => _pinnedItems;
        set
        {
            _pinnedItems = value;
            OnPropertyChanged(nameof(CanPin));
            ApplyPinnedState();
        }
    }

    private PinnedListViewModel? _pinnedList;

    /// <summary>Lista compartida que se pinta al principio del panel de carpetas.</summary>
    public PinnedListViewModel? PinnedList
    {
        get => _pinnedList;
        set => SetProperty(ref _pinnedList, value);
    }

    public bool CanPin => _pinnedItems is not null;

    public bool CanPinSelectedSession => CanPin && SelectedSessionOption?.Session is not null;

    public bool IsSelectedSessionPinned => SelectedSessionOption?.Session is { } session &&
                                           _pinnedItems?.IsPinned(PinnedItemKind.Session, session.Id) == true;

    public bool IsSelectedQueryPinned => SelectedQuery is { } query &&
                                         _pinnedItems?.IsPinned(PinnedItemKind.SavedSearch, query.Name) == true;

    /// <summary>Refleja en tarjetas y nodos del árbol si su nota está fijada, para que el menú contextual
    /// ofrezca la acción correcta. Solo compara rutas: no lee nada del disco.</summary>
    public void ApplyPinnedState()
    {
        if (_pinnedItems is { } service)
        {
            foreach (var card in Notes) card.IsPinned = service.IsNotePinned(card.Note.FullPath);
            foreach (var card in SimpleSearchResults) card.IsPinned = service.IsNotePinned(card.Note.FullPath);
            foreach (var node in Flatten(SimpleTreeRoots).Where(n => n.IsNote))
                node.IsPinned = service.IsNotePinned(node.FullPath);
        }
        OnPropertyChanged(nameof(IsSelectedSessionPinned));
        OnPropertyChanged(nameof(IsSelectedQueryPinned));
    }

    /// <summary>Fija o quita una nota. Acepta la tarjeta de la rejilla, el nodo del árbol o la propia nota
    /// (paleta de comandos).</summary>
    [RelayCommand]
    private void TogglePinNote(object? entry)
    {
        var path = entry switch
        {
            NoteCardViewModel card => card.Note.FullPath,
            NoteTreeItemViewModel { IsNote: true } node => node.FullPath,
            NoteFile note => note.FullPath,
            _ => null
        };
        if (_pinnedItems is null || path is null || _pinnedItems.TryGetNoteTarget(path) is not { } target) return;
        PinnedFailure.TryToggle(_pinnedItems, _notificationService, PinnedItemKind.Note, target);
    }

    [RelayCommand]
    private void TogglePinSelectedSession()
    {
        if (_pinnedItems is null || SelectedSessionOption?.Session is not { } session) return;
        PinnedFailure.TryToggle(_pinnedItems, _notificationService, PinnedItemKind.Session, session.Id);
        OnPropertyChanged(nameof(IsSelectedSessionPinned));
    }

    [RelayCommand]
    private void TogglePinSelectedQuery()
    {
        if (_pinnedItems is null || SelectedQuery is not { } query) return;
        PinnedFailure.TryToggle(_pinnedItems, _notificationService, PinnedItemKind.SavedSearch, query.Name);
        OnPropertyChanged(nameof(IsSelectedQueryPinned));
    }

    /// <summary>Aplica una vista guardada por su nombre, como si se eligiera en el selector. Devuelve si
    /// existía.</summary>
    public bool ApplySavedQuery(string name)
    {
        EnsureQueryVault();
        var query = SavedQueries.FirstOrDefault(q => string.Equals(q.Name, name, StringComparison.OrdinalIgnoreCase));
        if (query is null) return false;
        // La vista guardada se ve en la portada de Notas: con una nota abierta se vuelve a ella, sin
        // cerrar ninguna pestaña.
        if (ActiveEditor is not null) ShowBrowsingModeCommand.Execute(null);
        if (ReferenceEquals(SelectedQuery, query)) SelectedQuery = null;
        SelectedQuery = query;
        return true;
    }

}
