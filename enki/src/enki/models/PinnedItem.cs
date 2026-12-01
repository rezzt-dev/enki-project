using System;
using System.Text.Json.Serialization;

namespace enki.Models;

/// <summary>Tipo de contenido que se puede fijar (FC-01). Cada uno apunta a su entidad real por una
/// referencia estable, nunca a una copia.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PinnedItemKind
{
    Note,
    KanbanBoard,
    Session,
    SavedSearch,
    /// <summary>Búsqueda global guardada (FC-08); la referencia es su <see cref="Models.SavedSearch.Id"/>.
    /// <see cref="SavedSearch"/> sigue siendo la vista guardada de Notas por compatibilidad con los ajustes
    /// ya escritos.</summary>
    GlobalSearch
}

/// <summary>Referencia débil a algo fijado por el usuario, persistida por vault en
/// <see cref="VaultSettings.PinnedItems"/>. <see cref="Target"/> es la ruta de la nota relativa al vault
/// (con <c>/</c> como separador, para que el ajuste sea portable entre sistemas), el identificador del
/// tablero o de la sesión, o el nombre de la búsqueda guardada. Si el destino desaparece la referencia no se
/// borra sola: puede volver con la siguiente sincronización, así que se marca y se avisa una única vez.</summary>
public sealed class PinnedItem
{
    public PinnedItemKind Kind { get; set; }
    public string Target { get; set; } = string.Empty;
    public DateTime PinnedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Ya se avisó de que el destino no existe. Se limpia en cuanto vuelve a encontrarse, para que
    /// una segunda desaparición avise de nuevo.</summary>
    public bool MissingNotified { get; set; }

    public PinnedItem Clone() => (PinnedItem)MemberwiseClone();
}
