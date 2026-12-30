using System;
using System.Text.Json.Serialization;

namespace enki.Models;

/// <summary>Estado de finalización que exige una búsqueda guardada (FC-08). Solo tiene sentido para
/// tarjetas, tareas y recordatorios: con un valor distinto de <see cref="Any"/> las notas quedan fuera.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SavedSearchStatus
{
    Any,
    Open,
    Completed
}

/// <summary>Ventana de vencimiento que exige una búsqueda guardada (FC-08). Se mide sobre la fecha de
/// vencimiento de tarjetas y tareas y sobre el aviso de los recordatorios, en la hora local.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SavedSearchDue
{
    Any,
    Overdue,
    Today,
    Next7Days,
    NoDate
}

/// <summary>Búsqueda global guardada (FC-08): los criterios de la búsqueda de la barra de título —texto,
/// tipos de entidad y filtros de estado y vencimiento—, nunca sus resultados. Se recalcula siempre contra
/// las entidades reales (<see cref="Services.GlobalSearchEngine"/>). Persistida por vault en
/// <see cref="VaultSettings.SavedSearches"/>; los fijados la referencian por <see cref="Id"/>, así que
/// renombrarla no rompe el acceso. Generaliza las vistas guardadas de Notas (<see cref="NoteQuery"/>), que
/// siguen existiendo para los filtros propios de esa pantalla (propiedades, fechas y carpeta).</summary>
public sealed class SavedSearch
{
    public const int MaxNameLength = 60;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public bool IncludeNotes { get; set; } = true;
    public bool IncludeCards { get; set; } = true;
    public bool IncludeTasks { get; set; } = true;
    public bool IncludeReminders { get; set; } = true;
    public SavedSearchStatus Status { get; set; }
    public SavedSearchDue Due { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Hay algo por lo que buscar. Solo los tipos no bastan: «todas las notas» no es una búsqueda.</summary>
    [JsonIgnore]
    public bool HasCriteria => !string.IsNullOrWhiteSpace(Text) || Status != SavedSearchStatus.Any || Due != SavedSearchDue.Any;

    /// <summary>Los filtros de tarea están activos, así que las notas no pueden aparecer.</summary>
    [JsonIgnore]
    public bool UsesTaskFilters => Status != SavedSearchStatus.Any || Due != SavedSearchDue.Any;

    [JsonIgnore]
    public bool IncludesAnyType => IncludeNotes || IncludeCards || IncludeTasks || IncludeReminders;

    public SavedSearch Clone() => (SavedSearch)MemberwiseClone();

    /// <summary>Mismos criterios (sin contar nombre ni identificador).</summary>
    public bool HasSameCriteria(SavedSearch other) =>
        string.Equals(Text.Trim(), other.Text.Trim(), StringComparison.OrdinalIgnoreCase)
        && IncludeNotes == other.IncludeNotes && IncludeCards == other.IncludeCards
        && IncludeTasks == other.IncludeTasks && IncludeReminders == other.IncludeReminders
        && Status == other.Status && Due == other.Due;
}
