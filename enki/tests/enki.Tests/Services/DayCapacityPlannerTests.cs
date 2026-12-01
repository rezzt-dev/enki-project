using System;
using System.Linq;
using enki.Services;
using enki.ViewModels;
using Material.Icons;
using Xunit;

namespace enki.Tests.Services;

public sealed class DayCapacityPlannerTests
{
    private static readonly DateTime Day = new(2030, 6, 3);
    private static CalendarItemViewModel Item(int hour, int duration, bool allDay = false) => new()
    {
        SourceId = Guid.NewGuid().ToString(), SourceType = CalendarItemSourceType.Kanban,
        Title = "Tarea", MomentUtc = Day.AddHours(hour).ToUniversalTime(), IsAllDay = allDay,
        IsCompleted = false, DurationMinutes = duration, LayerKey = "kanban", LayerColorHex = "#ffffff",
        IconKind = MaterialIconKind.ViewColumnOutline
    };
    private static DayCapacityPlanner.Candidate Candidate(string id, int minutes, CalendarItemPriority priority = CalendarItemPriority.None,
        DateTime? due = null) => new(CalendarItemSourceType.Kanban, id, id, priority, due, minutes);

    [Fact]
    public void Balance_MergesBusyIntervals_ButCountsConcurrentWorkAndUntimedEstimates()
    {
        var balance = DayCapacityPlanner.Calculate(Day, 9, 12,
            [Item(9, 120), Item(10, 120), Item(0, 60, true)], 30);
        Assert.Equal(180, balance.CapacityMinutes);
        Assert.Equal(300, balance.LoadMinutes);
        Assert.Equal(0, balance.FreeMinutes);
        Assert.True(balance.IsOverloaded);
        Assert.True(balance.HasOverlaps);
    }

    [Fact]
    public void Balance_IgnoresCompletedOpeningMilestonesAndExternalDates()
    {
        var balance = DayCapacityPlanner.Calculate(Day, 9, 18,
            [Item(9, 60) with { IsCompleted = true }, Item(10, 60) with { IsOpeningMilestone = true },
             Item(0, 1440, true) with { SourceType = CalendarItemSourceType.ExternalCalendar }], 30);
        Assert.Equal(0, balance.LoadMinutes);
        Assert.Equal(540, balance.FreeMinutes);
        Assert.False(balance.HasOverlaps);
    }

    [Fact]
    public void Balance_ClipsOvernightBlocksAtWorkingHours()
    {
        var previousDay = Item(23, 720) with { MomentUtc = Day.AddDays(-1).AddHours(23).ToUniversalTime() };
        var balance = DayCapacityPlanner.Calculate(Day, 9, 18, [previousDay], 30);
        Assert.Equal(120, balance.LoadMinutes);
        Assert.Equal(420, balance.FreeMinutes);
    }

    [Fact]
    public void Proposal_UsesPriorityThenDueThenDuration_AndSkipsExistingBlocks()
    {
        var plan = DayCapacityPlanner.Propose(Day, 9, 12, [Item(10, 60)],
            [Candidate("low", 30), Candidate("dated", 30, CalendarItemPriority.High, Day),
             Candidate("long", 60, CalendarItemPriority.High), Candidate("short", 30, CalendarItemPriority.High)], 30, Day);
        Assert.Equal(new[] { "dated", "short", "long" }, plan.Slots.Select(s => s.Item.SourceId));
        Assert.Equal(new[] { 9.0, 9.5, 11 }, plan.Slots.Select(s => s.StartLocal.TimeOfDay.TotalHours));
        Assert.Equal(1, plan.UnplacedCount);
    }

    [Fact]
    public void Proposal_DoesNotSplitLargeTasks_AndStillFitsSmallerTasks()
    {
        var plan = DayCapacityPlanner.Propose(Day, 9, 12, [Item(10, 60)],
            [Candidate("large", 90, CalendarItemPriority.High), Candidate("small", 60)], 30, Day);
        Assert.Single(plan.Slots);
        Assert.Equal("small", plan.Slots[0].Item.SourceId);
        Assert.Equal(1, plan.UnplacedCount);
    }

    [Fact]
    public void Proposal_ExcludesPastTime_AndRoundsForward()
    {
        var plan = DayCapacityPlanner.Propose(Day, 9, 18, [], [Candidate("task", 30)], 30, Day.AddHours(10).AddMinutes(2));
        Assert.Equal(Day.AddHours(10).AddMinutes(5), plan.Slots.Single().StartLocal);
        var past = DayCapacityPlanner.Propose(Day, 9, 18, [], [Candidate("task", 30)], 30, Day.AddDays(1));
        Assert.Empty(past.Slots);
        Assert.Equal(1, past.UnplacedCount);
    }

    [Fact]
    public void Proposal_DeduplicatesSources_AndKeepsGhostOccurrencesAsBusy()
    {
        var plan = DayCapacityPlanner.Propose(Day, 9, 11, [Item(9, 60) with { IsGhostOccurrence = true }],
            [Candidate("task", 30), Candidate("task", 30)], 30, Day);
        Assert.Single(plan.Slots);
        Assert.Equal(Day.AddHours(10), plan.Slots[0].StartLocal);
    }

    [Theory]
    [InlineData(null, 30, 30)]
    [InlineData(0, 45, 45)]
    [InlineData(90, 30, 90)]
    public void Estimate_UsesDefaultOnlyWhenMissing(int? minutes, int fallback, int expected) =>
        Assert.Equal(expected, DayCapacityPlanner.Estimate(minutes, fallback));
}
