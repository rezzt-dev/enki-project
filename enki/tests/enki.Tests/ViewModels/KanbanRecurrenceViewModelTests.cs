using System;
using System.IO;
using System.Linq;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.ViewModels;

/// <summary>Tarjetas recurrentes (FC-09) desde el tablero: el movimiento a «Hecho», el editor y el
/// calendario.</summary>
public class KanbanRecurrenceViewModelTests : IDisposable
{
    private readonly string _storageDirectory =
        Path.Combine(Path.GetTempPath(), "enki-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_storageDirectory)) Directory.Delete(_storageDirectory, recursive: true);
    }

    private KanbanViewModel CreateViewModel(out KanbanService kanbanService, out NotificationService notifications)
    {
        var settingsService = new SettingsService(_storageDirectory);
        var authService = new PolarAuthService(settingsService);
        var restClient = new SupabaseRestClient(authService);
        var taskService = new PolarTaskService(_storageDirectory);
        var reminderService = new ReminderService(_storageDirectory);
        var syncService = new PolarSyncService(authService, restClient, taskService, reminderService, settingsService);
        var taskManagement = new PolarTaskManagementViewModel(taskService, syncService);
        kanbanService = new KanbanService(_storageDirectory);
        notifications = new NotificationService(settingsService, _storageDirectory);
        return new KanbanViewModel(kanbanService, authService, taskManagement, notificationService: notifications);
    }

    private static KanbanCardViewModel AddCard(KanbanColumnViewModel column, PolarRecurrence recurrence)
    {
        var card = new KanbanCard
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = "Informe semanal",
            DueDateUtc = DateTime.UtcNow.AddHours(2),
            Recurrence = recurrence,
            Subtasks = [new KanbanSubtask { Id = "s1", Title = "Datos" }]
        };
        var vm = new KanbanCardViewModel(card);
        column.Cards.Add(vm);
        column.Column.Cards.Add(card);
        return vm;
    }

    [Fact]
    public void MoveCard_RecurringIntoDone_CreatesNextOccurrenceInBacklog()
    {
        var vm = CreateViewModel(out var kanban, out var notifications);
        var backlog = vm.Columns.First(c => c.Column.Role == CoreColumnRole.Backlog);
        var done = vm.Columns.First(c => c.Column.Role == CoreColumnRole.Done);
        var card = AddCard(backlog, PolarRecurrence.Weekly);
        var before = backlog.Cards.Where(c => c != card).ToList();

        vm.MoveCard(card, done, beforeCard: null);

        Assert.NotNull(card.Card.CompletedAtUtc);
        Assert.All(card.Card.Subtasks, s => Assert.True(s.IsDone));
        var next = Assert.Single(backlog.Cards.Except(before));
        Assert.Same(next, backlog.Cards[^1]);
        Assert.Equal(card.Card.NextOccurrenceId, next.Card.Id);
        Assert.Null(next.Card.CompletedAtUtc);
        Assert.All(next.Card.Subtasks, s => Assert.False(s.IsDone));
        Assert.True(next.IsRecurring);
        Assert.Contains(next.Card, backlog.Column.Cards);
        Assert.Contains(notifications.Notifications, n => n.Severity == NotificationSeverity.Success);

        // Persistido: un servicio nuevo sobre el mismo disco ve las dos tarjetas.
        var reloaded = new KanbanService(_storageDirectory);
        Assert.NotNull(reloaded.FindCardLocation(next.Card.Id));
    }

    [Fact]
    public void MoveCard_OutOfDoneAndBack_DoesNotDuplicateOccurrence()
    {
        var vm = CreateViewModel(out _, out _);
        var backlog = vm.Columns.First(c => c.Column.Role == CoreColumnRole.Backlog);
        var progress = vm.Columns.First(c => c.Column.Role == CoreColumnRole.InProgress);
        var done = vm.Columns.First(c => c.Column.Role == CoreColumnRole.Done);
        var card = AddCard(progress, PolarRecurrence.Daily);
        var before = backlog.Cards.Count;

        vm.MoveCard(card, done, beforeCard: null);
        vm.MoveCard(card, progress, beforeCard: null);
        vm.MoveCard(card, done, beforeCard: null);

        Assert.Equal(before + 1, backlog.Cards.Count);
    }

    [Fact]
    public void MoveCard_NonRecurringIntoDone_CreatesNothing()
    {
        var vm = CreateViewModel(out _, out _);
        var backlog = vm.Columns.First(c => c.Column.Role == CoreColumnRole.Backlog);
        var done = vm.Columns.First(c => c.Column.Role == CoreColumnRole.Done);
        var card = AddCard(backlog, PolarRecurrence.None);
        var before = backlog.Cards.Count - 1;

        vm.MoveCard(card, done, beforeCard: null);

        Assert.Equal(before, backlog.Cards.Count);
        Assert.Null(card.Card.NextOccurrenceId);
    }

    [Fact]
    public void Editor_RecurrenceRequiresDueDate()
    {
        var vm = CreateViewModel(out _, out _);
        var backlog = vm.Columns.First(c => c.Column.Role == CoreColumnRole.Backlog);
        var editor = KanbanCardEditorViewModel.ForCreate(backlog, vm.Columns);
        editor.Title = "Sin fecha";
        editor.SelectRecurrenceCommand.Execute("Monthly");

        Assert.False(editor.CanChooseRecurrence);
        Assert.True(editor.ShowRecurrenceNeedsDueDate);
        Assert.Equal(PolarRecurrence.None, editor.BuildCard("a").Recurrence);
        Assert.Equal(string.Empty, editor.RecurrenceSummaryLabel);

        editor.DueDate = DateTime.Today.AddDays(1);

        Assert.True(editor.CanChooseRecurrence);
        Assert.Equal(PolarRecurrence.Monthly, editor.BuildCard("b").Recurrence);
        Assert.NotEqual(string.Empty, editor.RecurrenceSummaryLabel);
    }

    [Fact]
    public void Editor_ForEdit_LoadsAndAppliesRecurrence()
    {
        var vm = CreateViewModel(out _, out _);
        var backlog = vm.Columns.First(c => c.Column.Role == CoreColumnRole.Backlog);
        var card = AddCard(backlog, PolarRecurrence.Yearly);

        var editor = KanbanCardEditorViewModel.ForEdit(backlog, card, vm.Columns);
        Assert.Equal(PolarRecurrence.Yearly, editor.Recurrence);

        editor.SelectRecurrenceCommand.Execute("None");
        editor.ApplyTo(card.Card);
        Assert.Equal(PolarRecurrence.None, card.Card.Recurrence);
    }

    [Fact]
    public void GhostOccurrences_OnlyForCardsThatHaveNotSpawned()
    {
        var due = new DateTime(2026, 5, 1, 9, 0, 0, DateTimeKind.Utc);
        var card = new KanbanCard { Id = "k", Title = "Diaria", DueDateUtc = due, Recurrence = PolarRecurrence.Daily };
        var start = due;
        var end = due.AddDays(4);

        var ghosts = CalendarAggregationService.BuildGhostOccurrences(card, "Pendiente", start, end);
        Assert.Equal(3, ghosts.Count);
        Assert.All(ghosts, g => Assert.True(g.IsGhostOccurrence));
        Assert.All(ghosts, g => Assert.Equal(CalendarItemSourceType.Kanban, g.SourceType));

        card.NextOccurrenceId = "siguiente";
        Assert.Empty(CalendarAggregationService.BuildGhostOccurrences(card, "Pendiente", start, end));
    }
}
