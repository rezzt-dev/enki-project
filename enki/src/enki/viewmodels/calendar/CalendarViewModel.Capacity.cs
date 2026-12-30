using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

public sealed partial class CalendarViewModel
{
    [ObservableProperty] private bool _capacityEnabled;
    [ObservableProperty] private CalendarCapacitySummary? _dayCapacity;
    [ObservableProperty] private bool _hasCapacityPlan;
    [ObservableProperty] private string _capacityPlanStatus = string.Empty;
    public ObservableCollection<CalendarPlanEntryViewModel> CapacityPlan { get; } = [];
    public string CapacityDateLabel => ReferenceDate.ToString("D", CultureInfo.CurrentCulture);
    private bool _applyingCapacityPlan;

    public void ApplyCapacitySettings() => Rebuild();

    private List<CalendarItemViewModel> CapacityItems(DateTime day) =>
        _aggregationService.BuildItems(day.Date.ToUniversalTime(), day.Date.AddDays(1).ToUniversalTime(),
            includeOverlappingItems: true, fallbackDurationMinutes: _settingsService.Settings.CalendarPlannerDefaultMinutes);

    private CalendarCapacitySummary? BuildCapacity(DateTime day, IReadOnlyList<CalendarItemViewModel> items) =>
        !CapacityEnabled ? null : new CalendarCapacitySummary(
            DayCapacityPlanner.Calculate(day, WorkingHoursStart, WorkingHoursEnd, items,
                _settingsService.Settings.CalendarPlannerDefaultMinutes),
            _settingsService.Settings.CalendarCapacityWarningsEnabled);

    private void RebuildCapacity()
    {
        CapacityEnabled = _settingsService.Settings.CalendarCapacityEnabled;
        IReadOnlyList<CalendarItemViewModel> items = [];
        if (CapacityEnabled)
        {
            var dates = WeekColumns.Select(c => c.Date).Append(ReferenceDate.Date).ToArray();
            items = _aggregationService.BuildItems(dates.Min().ToUniversalTime(), dates.Max().AddDays(1).ToUniversalTime(),
                includeOverlappingItems: true, fallbackDurationMinutes: _settingsService.Settings.CalendarPlannerDefaultMinutes);
        }
        DayCapacity = BuildCapacity(ReferenceDate, items);
        OnPropertyChanged(nameof(CapacityDateLabel));
        if (!_applyingCapacityPlan) ClearCapacityPlan();
        foreach (var column in WeekColumns) column.Capacity = BuildCapacity(column.Date, items);
    }

    private IEnumerable<DayCapacityPlanner.Candidate> CapacityCandidates()
    {
        var fallback = _settingsService.Settings.CalendarPlannerDefaultMinutes;
        // El panel ya existente determina el ámbito de los candidatos sin fecha. Los bloques ocupados,
        // en cambio, incluyen todas las capas y no dependen de la búsqueda ni de los filtros visuales.
        foreach (var item in UnscheduledItems.Where(i => !i.IsCompleted && CanPlanSource(i.SourceType, i.SourceId)))
            yield return new(item.SourceType, item.SourceId, item.Title, item.Priority, null,
                DayCapacityPlanner.Estimate(item.DurationMinutes, fallback));
        foreach (var item in BuildFilteredItems(ReferenceDate.Date.ToUniversalTime(), ReferenceDate.Date.AddDays(1).ToUniversalTime())
                     .Where(i => i.IsAllDay
                     && i.CanMove && !i.IsCompleted && !i.IsOpeningMilestone && CanPlanSource(i.SourceType, i.SourceId)))
            yield return new(item.SourceType, item.SourceId, item.Title, item.Priority, item.MomentLocal,
                DayCapacityPlanner.Estimate(item.DurationMinutes ?? item.EstimatedDurationMinutes, fallback));
    }

    private bool CanPlanSource(CalendarItemSourceType type, string id)
    {
        if (type != CalendarItemSourceType.Kanban) return true;
        var location = _kanbanService.FindCardLocation(id);
        return location is not null && !KanbanDependencies.IsFinished(location.Card, location.Column)
            && !KanbanDependencies.IsBlocked(location.Board, location.Card);
    }

    private DayCapacityPlanner.Plan BuildCapacityPlan()
    {
        var items = CapacityItems(ReferenceDate);
        return DayCapacityPlanner.Propose(ReferenceDate, WorkingHoursStart, WorkingHoursEnd, items,
            CapacityCandidates(), _settingsService.Settings.CalendarPlannerDefaultMinutes, DateTime.Now);
    }

    /// <summary>Los servicios modifican su entidad antes de guardar. Si el guardado falla, restaurar
    /// esos campos en memoria evita que un intento fallido reaparezca en el siguiente guardado.</summary>
    private Action CapturePlanRollback(DayCapacityPlanner.Candidate item)
    {
        switch (item.SourceType)
        {
            case CalendarItemSourceType.Kanban when _kanbanService.FindCardLocation(item.SourceId) is { } location:
            {
                var card = location.Card;
                var previous = (card.DueDateUtc, card.DurationMinutes);
                return () => (card.DueDateUtc, card.DurationMinutes) = previous;
            }
            case CalendarItemSourceType.PolarTask when _polarTaskService.Store.Tasks.FirstOrDefault(t => t.Id == item.SourceId) is { } task:
            {
                var previous = (task.DueDateUtc, task.DurationMinutes, task.UpdatedAtUtc, task.Dirty, task.Tags);
                return () => (task.DueDateUtc, task.DurationMinutes, task.UpdatedAtUtc, task.Dirty, task.Tags) = previous;
            }
            case CalendarItemSourceType.PolarSubtask when _polarTaskService.Store.Subtasks.FirstOrDefault(t => t.Id == item.SourceId) is { } subtask:
            {
                var previous = (subtask.DueDateUtc, subtask.UpdatedAtUtc, subtask.Dirty);
                return () => (subtask.DueDateUtc, subtask.UpdatedAtUtc, subtask.Dirty) = previous;
            }
            case CalendarItemSourceType.Reminder when _reminderService.ActiveReminders.FirstOrDefault(r => r.Id == item.SourceId) is { } reminder:
            {
                var previous = (reminder.NotifyAtUtc, reminder.DurationMinutes, reminder.IsTriggered,
                    reminder.AdvanceNoticeSentForUtc, reminder.UpdatedAtUtc, reminder.Dirty);
                return () => (reminder.NotifyAtUtc, reminder.DurationMinutes, reminder.IsTriggered,
                    reminder.AdvanceNoticeSentForUtc, reminder.UpdatedAtUtc, reminder.Dirty) = previous;
            }
            default: return () => { };
        }
    }

    [RelayCommand]
    private void ProposeCapacityPlan()
    {
        ClearCapacityPlan();
        if (!CapacityEnabled) return;
        var plan = BuildCapacityPlan();
        foreach (var slot in plan.Slots)
        {
            var entry = new CalendarPlanEntryViewModel(slot);
            entry.PropertyChanged += (_, _) => ApplyCapacityPlanCommand.NotifyCanExecuteChanged();
            CapacityPlan.Add(entry);
        }
        HasCapacityPlan = true;
        CapacityPlanStatus = string.Format(CultureInfo.CurrentCulture,
            LocalizationService.Instance["Calendar_Capacity_Preview"], plan.Slots.Count, plan.UnplacedCount);
    }

    [RelayCommand]
    private void ClearCapacityPlan()
    {
        CapacityPlan.Clear();
        HasCapacityPlan = false;
        CapacityPlanStatus = string.Empty;
    }

    partial void OnHasCapacityPlanChanged(bool value) => ApplyCapacityPlanCommand.NotifyCanExecuteChanged();

    private bool CanApplyCapacityPlan() => CapacityEnabled && HasCapacityPlan && CapacityPlan.Any(e => e.IsSelected);

    [RelayCommand(CanExecute = nameof(CanApplyCapacityPlan))]
    private void ApplyCapacityPlan()
    {
        if (!CapacityEnabled || !HasCapacityPlan) return;
        var selected = CapacityPlan.Where(e => e.IsSelected).Select(e => e.Slot).ToArray();
        if (selected.Length == 0) return;
        var fresh = BuildCapacityPlan().Slots;
        // Revalidar también el paso del tiempo; los cambios de los servicios invalidan la vista previa
        // mediante Rebuild, pero el reloj puede haber avanzado desde «proponer».
        if (selected.Any(slot => !fresh.Contains(slot)))
        {
            ClearCapacityPlan();
            _notificationService.Push(LocalizationService.Instance["Calendar_Capacity_Title"],
                LocalizationService.Instance["Calendar_Capacity_Stale"], NotificationSeverity.Warning);
            return;
        }
        var applied = 0;
        _applyingCapacityPlan = true;
        try
        {
            foreach (var slot in selected)
            {
                // Las mismas rutas que el arrastre y el redimensionado; Polar conserva su cola Dirty
                // incluso sin conexión. No se crea un almacén ni una copia de las tareas.
                var rollback = CapturePlanRollback(slot.Item);
                try
                {
                    MoveItem(slot.Item.SourceType, slot.Item.SourceId, slot.StartLocal.Date, slot.StartLocal.TimeOfDay,
                        plannedDurationMinutes: slot.Item.Minutes);
                    applied++;
                }
                catch
                {
                    rollback();
                    throw;
                }
            }
            _notificationService.Push(LocalizationService.Instance["Calendar_Capacity_Title"],
                string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Calendar_Capacity_Applied"], applied));
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or TimeoutException or InvalidOperationException)
        {
            LogService.Warning("No se pudo guardar el plan de capacidad completo", ex);
            _notificationService.Push(LocalizationService.Instance["Calendar_Capacity_Title"],
                string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Calendar_Capacity_Failed"], applied),
                NotificationSeverity.Error);
        }
        finally
        {
            _applyingCapacityPlan = false;
            ClearCapacityPlan();
            Rebuild();
        }
    }
}
