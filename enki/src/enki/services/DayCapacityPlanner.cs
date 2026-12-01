using System;
using System.Collections.Generic;
using System.Linq;
using enki.ViewModels;

namespace enki.Services;

/// <summary>Balance y planificación determinista sin persistencia. Los intervalos se fusionan antes de
/// buscar huecos; las estimaciones sin hora añaden carga, pero no bloquean una franja concreta.</summary>
public static class DayCapacityPlanner
{
    public sealed record Candidate(CalendarItemSourceType SourceType, string SourceId, string Title,
        CalendarItemPriority Priority, DateTime? DueLocal, int Minutes);
    public sealed record Slot(Candidate Item, DateTime StartLocal)
    {
        public DateTime EndLocal => StartLocal.AddMinutes(Item.Minutes);
    }
    public sealed record Balance(int CapacityMinutes, int LoadMinutes, int FreeMinutes, bool HasOverlaps)
    {
        public bool IsOverloaded => LoadMinutes > CapacityMinutes;
    }
    public sealed record Plan(IReadOnlyList<Slot> Slots, int UnplacedCount);

    private static DateTime RoundForward(DateTime date) => new(
        (date.Ticks + TimeSpan.TicksPerMinute * 5 - 1) / (TimeSpan.TicksPerMinute * 5) *
        (TimeSpan.TicksPerMinute * 5), DateTimeKind.Local);

    public static int Estimate(int? minutes, int fallback) => minutes is > 0
        ? minutes.Value : Math.Clamp(fallback, 5, 480);

    private static List<(DateTime Start, DateTime End)> Busy(DateTime day, int startHour, int endHour,
        IEnumerable<CalendarItemViewModel> items, int fallback, out int load, out bool overlaps)
    {
        var start = day.Date.AddHours(Math.Clamp(startHour, 0, 23));
        var end = day.Date.AddHours(Math.Clamp(endHour, Math.Clamp(startHour, 0, 23) + 1, 24));
        var intervals = new List<(DateTime Start, DateTime End)>();
        load = 0;
        foreach (var item in items.Where(i => !i.IsOpeningMilestone && !i.IsCompleted))
        {
            if (item.IsAllDay)
            {
                // Los eventos externos de día completo son fechas señaladas, no reuniones de 24 h.
                if (item.SourceType != CalendarItemSourceType.ExternalCalendar && item.MomentLocal.Date == day.Date)
                    load += Estimate(item.DurationMinutes ?? item.EstimatedDurationMinutes, fallback);
                continue;
            }
            var itemEnd = item.MomentLocal.AddMinutes(Estimate(item.DurationMinutes ?? item.EstimatedDurationMinutes, fallback));
            var clippedStart = item.MomentLocal > start ? item.MomentLocal : start;
            var clippedEnd = itemEnd < end ? itemEnd : end;
            if (clippedEnd <= clippedStart) continue;
            load += (int)Math.Ceiling((clippedEnd - clippedStart).TotalMinutes);
            intervals.Add((clippedStart, clippedEnd));
        }
        var merged = new List<(DateTime Start, DateTime End)>();
        overlaps = false;
        foreach (var interval in intervals.OrderBy(i => i.Start).ThenBy(i => i.End))
        {
            if (merged.Count == 0 || interval.Start >= merged[^1].End) merged.Add(interval);
            else
            {
                overlaps = true;
                var previous = merged[^1];
                merged[^1] = (previous.Start, interval.End > previous.End ? interval.End : previous.End);
            }
        }
        return merged;
    }

    public static Balance Calculate(DateTime day, int startHour, int endHour,
        IEnumerable<CalendarItemViewModel> items, int fallback)
    {
        var busy = Busy(day, startHour, endHour, items, fallback, out var load, out var overlaps);
        var capacity = (Math.Clamp(endHour, Math.Clamp(startHour, 0, 23) + 1, 24) - Math.Clamp(startHour, 0, 23)) * 60;
        return new Balance(capacity, load, capacity - (int)busy.Sum(i => (i.End - i.Start).TotalMinutes), overlaps);
    }

    /// <summary>No adelanta trabajo al pasado, no divide tareas y nunca desplaza bloques existentes.
    /// Los candidatos de la fecha elegida preceden a los que no tienen vencimiento a igual prioridad.</summary>
    public static Plan Propose(DateTime day, int startHour, int endHour,
        IEnumerable<CalendarItemViewModel> items, IEnumerable<Candidate> candidates, int fallback, DateTime nowLocal)
    {
        var busy = Busy(day, startHour, endHour, items, fallback, out _, out _);
        var start = day.Date.AddHours(Math.Clamp(startHour, 0, 23));
        var end = day.Date.AddHours(Math.Clamp(endHour, Math.Clamp(startHour, 0, 23) + 1, 24));
        if (nowLocal > start) start = nowLocal;
        // Redondear hacia delante para conservar la granularidad de cinco minutos del calendario.
        start = RoundForward(start);
        var free = new List<(DateTime Start, DateTime End)>();
        foreach (var interval in busy)
        {
            if (interval.Start > start) free.Add((start, interval.Start));
            if (interval.End > start) start = RoundForward(interval.End);
        }
        if (start < end) free.Add((start, end));
        var result = new List<Slot>();
        var unplaced = 0;
        foreach (var item in candidates.DistinctBy(c => (c.SourceType, c.SourceId))
                     .OrderByDescending(c => c.Priority).ThenBy(c => c.DueLocal ?? DateTime.MaxValue)
                     .ThenBy(c => c.Minutes).ThenBy(c => c.SourceId, StringComparer.Ordinal))
        {
            var index = -1;
            var slotStart = default(DateTime);
            for (var i = 0; i < free.Count && index < 0; i++)
            {
                var proposedStart = free[i].Start;
                while (item.Minutes > 0 && (free[i].End - proposedStart).TotalMinutes >= item.Minutes)
                {
                    var proposedEnd = proposedStart.AddMinutes(item.Minutes);
                    if (!TimeZoneInfo.Local.IsInvalidTime(proposedStart) && !TimeZoneInfo.Local.IsAmbiguousTime(proposedStart)
                        && !TimeZoneInfo.Local.IsInvalidTime(proposedEnd) && !TimeZoneInfo.Local.IsAmbiguousTime(proposedEnd)
                        && TimeZoneInfo.Local.GetUtcOffset(proposedStart) == TimeZoneInfo.Local.GetUtcOffset(proposedEnd))
                    {
                        index = i;
                        slotStart = proposedStart;
                        break;
                    }
                    proposedStart = proposedStart.AddMinutes(5);
                }
            }
            if (index < 0) { unplaced++; continue; }
            result.Add(new Slot(item, slotStart));
            free[index] = (RoundForward(slotStart.AddMinutes(item.Minutes)), free[index].End);
        }
        return new Plan(result, unplaced);
    }
}
