using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Serialization;

namespace enki.Models;

public sealed class KanbanCard
{
    public required string Id { get; set; }
    public required string Title { get; set; }
    public string Description { get; set; } = string.Empty;
    public KanbanPriority Priority { get; set; } = KanbanPriority.Medium;
    /// <summary>Fecha de apertura opcional; el cierre se conserva en DueDateUtc.</summary>
    public DateTime? StartDateUtc { get; set; }
    public DateTime? DueDateUtc { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>When this card was last moved into the "Hecho" core column (<see cref="CoreColumnRole.Done"/>),
    /// or <c>null</c> if it isn't there right now — set/cleared by <c>ViewModels.KanbanViewModel.MoveCard</c>,
    /// the single chokepoint every card move (drag&amp;drop and subtask automation alike) already goes
    /// through. Feeds "tareas completadas por semana" in <see cref="Services.StatisticsAggregationService"/>;
    /// before this field existed, completion was only inferable from which column a card currently sits in,
    /// with no record of *when* it got there.</summary>
    public DateTime? CompletedAtUtc { get; set; }

    /// <summary>Fecha en la que la tarjeta se archivó desde la columna "Hecho"
    /// (<see cref="CoreColumnRole.Done"/>), o <c>null</c> si no está archivada — ver
    /// docs/agent-docs/kanban-tareas-archivadas.md. Archivar no mueve ni copia la tarjeta a ningún otro
    /// sitio: sigue viviendo en <see cref="KanbanColumn.Cards"/> de su columna, y es el tablero
    /// (<see cref="ViewModels.KanbanColumnViewModel"/>) el que deja de dibujarla. Por eso el Calendario,
    /// las Estadísticas, la búsqueda global y las "tareas vinculadas" de una nota la siguen viendo sin
    /// tener que consultar una segunda lista: solo el tablero conoce la distinción.</summary>
    public DateTime? ArchivedAtUtc { get; set; }

    /// <summary>Atajo de lectura de <see cref="ArchivedAtUtc"/>. <see cref="JsonIgnoreAttribute"/> porque
    /// es derivada: lo que se persiste es la fecha, no este booleano.</summary>
    [JsonIgnore]
    public bool IsArchived => ArchivedAtUtc is not null;

    /// <summary>La tarjeta ya está terminada: tiene fecha de completado o está archivada (archivar solo es
    /// posible desde "Hecho"). Una tarjeta terminada nunca cuenta como vencida. <see cref="JsonIgnoreAttribute"/>
    /// porque es derivada.</summary>
    [JsonIgnore]
    public bool IsCompleted => CompletedAtUtc is not null || IsArchived;

    public List<KanbanSubtask> Subtasks { get; set; } = [];

    /// <summary>Identificadores de las tarjetas del mismo tablero a las que esta tarjeta «bloquea»: no
    /// deberían empezar ni terminarse hasta que esta esté terminada (MED-07). Es la única mitad de la
    /// relación que se guarda; «bloqueada por» se deriva buscando este campo en las demás tarjetas
    /// (<see cref="Services.KanbanDependencies"/>), igual que las tareas vinculadas de una nota, así que
    /// nunca hay dos copias que puedan discrepar. Un identificador que ya no existe en el tablero (la
    /// tarjeta se borró o cambió de tablero) simplemente no cuenta.</summary>
    public List<string> Blocks { get; set; } = [];

    /// <summary>Etiquetas de texto libre compartidas con el resto del sistema (Notas, Polar). La
    /// serialización JSON del tablero las persiste automáticamente.</summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>Enlaces web (<c>http</c>/<c>https</c>) adjuntos a la tarjeta, en el orden en que el usuario
    /// los añadió. Se guardan ya normalizados por <see cref="Services.WebLinkNormalizer"/>, así que cada
    /// entrada es una URL absoluta lista para entregar al navegador del sistema vía
    /// <see cref="Services.UrlOpener"/>, que vuelve a filtrarla antes de abrirla.</summary>
    public List<string> Links { get; set; } = [];

    /// <summary>Ruta completa (<see cref="Models.NoteFile.FullPath"/>) de la nota vinculada a esta tarjeta,
    /// o <c>null</c> si no tiene ninguna — enlace nota↔tarea, "Capa 1". Es la mitad "tarea" del enlace
    /// nota↔tarea; la nota no guarda ningún campo recíproco, la
    /// sección "Tareas vinculadas" del editor de notas se deriva buscando este campo en todas las tarjetas
    /// (<see cref="Services.KanbanService"/>). Se mantiene sincronizado al renombrar/mover la nota
    /// (<see cref="Services.KanbanService.RelinkNotePath"/>); si la nota se elimina, el enlace queda
    /// apuntando a una ruta que ya no existe — mismo comportamiento tolerante que el resto del vault ante
    /// una nota borrada (ver <see cref="Services.VaultService.GetNote"/>).</summary>
    public string? LinkedNotePath { get; set; }

    /// <summary>Optional franja horaria (docs/calendar-feature/04-vistas-y-navegacion.md §5): minutes the
    /// card occupies starting at <see cref="DueDateUtc"/>, e.g. a 21:30 due time with
    /// <c>DurationMinutes = 45</c> renders as 21:30–22:15 in the calendar's Semana/Día grid. <c>null</c> or
    /// <c>0</c> means "sin duración" — same point-in-time behavior as before this field existed. Only
    /// meaningful when <see cref="DueDateUtc"/> carries a time of day (not local midnight); a duration on an
    /// all-day card is never rendered. Kanban-only by design: <c>PolarTask</c>/<c>Reminder</c> don't carry
    /// this field (see the calendar docs for why).</summary>
    public int? DurationMinutes { get; set; }

    /// <summary>Recurrencia de la tarjeta (FC-09): mismo enum que las tareas Polar y los recordatorios,
    /// así que el motor de fechas (<see cref="Services.PolarTaskService.CalculateNextDueDate"/>), el
    /// formateador y la expansión de ocurrencias del calendario son los mismos. Al pasar a la columna
    /// «Hecho», <see cref="Services.KanbanRecurrence"/> crea la siguiente ocurrencia como una tarjeta nueva
    /// con las subtareas sin marcar; esta se queda completada tal cual, así que cada ocurrencia cuenta una
    /// sola vez en las estadísticas. Exige vencimiento: sin <see cref="DueDateUtc"/> no hay fecha de la que
    /// partir. Los <c>kanban.json</c> anteriores no traen el campo y se leen como <c>None</c>.</summary>
    public PolarRecurrence Recurrence { get; set; } = PolarRecurrence.None;

    /// <summary>Identificador de la ocurrencia siguiente que ya se creó a partir de esta tarjeta, o
    /// <c>null</c> si todavía no. Es la marca que evita duplicados: si la tarjeta sale de «Hecho» y vuelve a
    /// entrar, la serie no genera una segunda copia. La siguiente ocurrencia es una tarjeta independiente;
    /// borrarla o editarla no toca a esta.</summary>
    public string? NextOccurrenceId { get; set; }

    /// <summary>True once <paramref name="dueUtc"/> is behind us. A due date carrying a specific time of
    /// day (anything but local midnight — the calendar-only picker always leaves it at midnight) is
    /// compared against the current instant; a plain calendar date is compared whole-day, so "vence hoy"
    /// stays true for the entire day instead of flipping to overdue the instant the clock passes 00:00.
    /// Shared by <see cref="ViewModels.KanbanCardViewModel.IsOverdue"/> and
    /// <see cref="ViewModels.ReminderItemViewModel"/>'s bucketing so both agree on the same cutoff.</summary>
    public static bool IsPastDue(DateTime dueUtc)
    {
        var local = dueUtc.ToLocalTime();
        return local.TimeOfDay != TimeSpan.Zero ? local < DateTime.Now : local.Date < DateTime.Now.Date;
    }

    public static string FormatDueLabel(DateTime dueUtc)
    {
        var local = dueUtc.ToLocalTime();
        return local.TimeOfDay != TimeSpan.Zero
            ? local.ToString("dd MMM HH:mm", CultureInfo.CurrentCulture)
            : local.ToString("dd MMM", CultureInfo.CurrentCulture);
    }
}
