using System;
using System.Globalization;
using System.IO;
using enki.Localization;
using enki.Models;
using enki.Services;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Una fila de la lista de elementos fijados, ya resuelta contra su entidad real.</summary>
public sealed class PinnedEntryViewModel(ResolvedPinnedItem resolved)
{
    public ResolvedPinnedItem Resolved { get; } = resolved;
    public PinnedItem Item => Resolved.Item;
    public string Title => Resolved.Title;
    public bool IsMissing => Resolved.State == PinnedItemState.Missing;
    public bool IsLocked => Resolved.State == PinnedItemState.Locked;

    public MaterialIconKind Icon => IsLocked ? MaterialIconKind.LockOutline : Item.Kind switch
    {
        PinnedItemKind.Note => MaterialIconKind.NoteTextOutline,
        PinnedItemKind.KanbanBoard => MaterialIconKind.ViewColumnOutline,
        PinnedItemKind.Session => MaterialIconKind.SitemapOutline,
        PinnedItemKind.GlobalSearch => MaterialIconKind.Magnify,
        _ => MaterialIconKind.FilterVariant
    };

    /// <summary>Segunda línea: tipo y ubicación, o el motivo por el que no se puede abrir.</summary>
    public string Detail
    {
        get
        {
            var loc = LocalizationService.Instance;
            if (IsMissing) return loc["Pinned_State_Missing"];
            var kind = loc["Pinned_Kind_" + Item.Kind];
            var detail = IsLocked ? loc["Pinned_State_Locked"] : Resolved.Detail;
            return detail.Length == 0 ? kind : string.Format(CultureInfo.CurrentCulture, "{0} · {1}", kind, detail);
        }
    }

    /// <summary>Búsqueda global guardada (FC-08) con su recuento en vivo; <c>null</c> para el resto de tipos.
    /// La comparte con el popup de búsqueda, así que el recuento se actualiza solo.</summary>
    public SavedSearchItemViewModel? Search { get; init; }

    public string UnpinAccessibleName => string.Format(CultureInfo.CurrentCulture,
        LocalizationService.Instance["Pinned_UnpinNamed"], Title);
}
