using System;
using System.Linq;
using enki.Models;

namespace enki.Services;

/// <summary>Regla «al completar, crear la siguiente» de las tarjetas Kanban recurrentes (FC-09). Lógica
/// pura y sin estado: el viewmodel del tablero decide cuándo llamarla (al pasar una tarjeta a la columna
/// «Hecho», el mismo punto que sella <see cref="KanbanCard.CompletedAtUtc"/>) y dónde colocar el resultado.
/// Reutiliza el motor de recurrencia de Polar y recordatorios (<see cref="PolarTaskService.AdvanceUntilAfter"/>),
/// así que la hora de pared se conserva a través de los cambios de horario y un valor corrupto nunca
/// cuelga el bucle.</summary>
public static class KanbanRecurrence
{
    /// <summary>La tarjeta debe generar ocurrencia al completarse: tiene recurrencia, vencimiento y aún
    /// no generó la siguiente.</summary>
    public static bool ShouldSpawn(KanbanCard card) =>
        card.Recurrence != PolarRecurrence.None && card.DueDateUtc is not null && card.NextOccurrenceId is null;

    /// <summary>Siguiente vencimiento de la serie: la primera ocurrencia posterior tanto al vencimiento
    /// actual como al momento de completar. Así una tarjeta diaria olvidada una semana no genera una copia
    /// ya vencida, y una completada antes de tiempo salta a la siguiente fecha y no al mismo día.</summary>
    public static DateTime? NextDueDate(KanbanCard card, DateTime nowUtc, TimeZoneInfo? timeZone = null)
    {
        if (card.Recurrence == PolarRecurrence.None || card.DueDateUtc is not { } due) return null;
        var threshold = due > nowUtc ? due : nowUtc;
        return PolarTaskService.AdvanceUntilAfter(due, card.Recurrence, threshold, timeZone);
    }

    /// <summary>Construye la siguiente ocurrencia de <paramref name="completed"/> y apunta su identificador
    /// en <see cref="KanbanCard.NextOccurrenceId"/>. Devuelve <c>null</c> (sin tocar nada) si la tarjeta no
    /// debe generar ocurrencia o la recurrencia no avanza. Copia el contenido de la tarjeta; no copia las
    /// dependencias «bloquea a» (relacionan instancias concretas), la fecha de completado ni el archivado.
    /// La apertura, si la hay, se desplaza lo mismo que el vencimiento para conservar el intervalo.</summary>
    public static KanbanCard? CreateNextOccurrence(KanbanCard completed, DateTime nowUtc, TimeZoneInfo? timeZone = null)
    {
        if (!ShouldSpawn(completed) || NextDueDate(completed, nowUtc, timeZone) is not { } nextDue) return null;

        var zone = timeZone ?? TimeZoneInfo.Local;
        var dayShift = (ToLocal(nextDue, zone).Date - ToLocal(completed.DueDateUtc!.Value, zone).Date).Days;
        var next = new KanbanCard
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = completed.Title,
            Description = completed.Description,
            Priority = completed.Priority,
            StartDateUtc = completed.StartDateUtc is { } start ? ShiftStart(start, dayShift, zone) : null,
            DueDateUtc = nextDue,
            CreatedUtc = nowUtc,
            DurationMinutes = completed.DurationMinutes,
            Tags = [.. completed.Tags],
            Links = [.. completed.Links],
            LinkedNotePath = completed.LinkedNotePath,
            Recurrence = completed.Recurrence,
            Subtasks = completed.Subtasks
                .Select(s => new KanbanSubtask { Id = Guid.NewGuid().ToString("N"), Title = s.Title, IsDone = false })
                .ToList()
        };

        completed.NextOccurrenceId = next.Id;
        return next;
    }

    private static DateTime ToLocal(DateTime utc, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);

    /// <summary>Desplaza la apertura en días de calendario locales (no en horas UTC), para que una apertura
    /// a medianoche local siga a medianoche tras un cambio de horario. Sin desbordar los extremos de
    /// <see cref="DateTime"/>.</summary>
    private static DateTime ShiftStart(DateTime start, int days, TimeZoneInfo zone)
    {
        try { return TimeZoneInfo.ConvertTimeToUtc(ToLocal(start, zone).AddDays(days), zone); }
        catch (ArgumentException) { return start; }
    }
}
