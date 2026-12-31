using System;
using System.IO;
using System.Linq;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.ViewModels;

public sealed class CalendarCapacityViewModelTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "enki-capacity-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsService _settings;
    private readonly KanbanService _kanban;
    private readonly PolarTaskService _tasks;
    private readonly CalendarViewModel _vm;
    private readonly DateTime _day = DateTime.Today.AddDays(7);

    public CalendarCapacityViewModelTests()
    {
        _settings = new SettingsService(_directory, new Services.TestPolarCredentialStore());
        _settings.Settings.PolarLinked = true;
        _settings.Settings.PolarAccessToken = "test-token";
        _kanban = new KanbanService(_directory);
        foreach (var column in _kanban.AllColumns) column.Cards.Clear();
        _tasks = new PolarTaskService(_directory);
        var auth = new PolarAuthService(_settings, baseUrl: "https://test.example", anonKey: "test-key");
        var reminders = new ReminderService(_directory);
        var colors = new CalendarLayerColorService(_kanban, _tasks, auth, _settings);
        var aggregation = new CalendarAggregationService(_kanban, _tasks, reminders, auth, colors);
        _vm = new CalendarViewModel(aggregation, colors, _kanban, _tasks, reminders, auth, _settings,
            new NotificationService(_settings, _directory), _ => { });
        _vm.SelectMiniDayCommand.Execute(new CalendarMiniDayViewModel(_day, true, false, false, false));
    }

    private KanbanCard AddCard(int? minutes = null)
    {
        var card = new KanbanCard { Id = Guid.NewGuid().ToString(), Title = "Planificar", DurationMinutes = minutes };
        _kanban.DefaultBoard.Columns.First(c => c.Role != CoreColumnRole.Done).Cards.Add(card);
        _kanban.Save();
        return card;
    }

    [Fact]
    public void Preview_DoesNotWrite_AndSelectionUsesActualEntityAndPersistsDefaultDuration()
    {
        var first = AddCard();
        var second = AddCard(45);
        _vm.ProposeCapacityPlanCommand.Execute(null);
        Assert.True(_vm.HasCapacityPlan);
        Assert.Equal(2, _vm.CapacityPlan.Count);
        Assert.Null(first.DueDateUtc);
        Assert.Null(second.DueDateUtc);
        _vm.CapacityPlan.Single(p => p.Slot.Item.SourceId == second.Id).IsSelected = false;
        _vm.ApplyCapacityPlanCommand.Execute(null);
        Assert.NotNull(first.DueDateUtc);
        Assert.Equal(30, first.DurationMinutes);
        Assert.Null(second.DueDateUtc);
        Assert.False(_vm.HasCapacityPlan);
        var persisted = new KanbanService(_directory).FindCardLocation(first.Id)!.Card;
        Assert.Equal(first.DueDateUtc, persisted.DueDateUtc);
        Assert.Equal(30, persisted.DurationMinutes);
    }

    [Fact]
    public void Disable_ClearsPreview_PreservesData_AndPreventsApplying()
    {
        var card = AddCard(90);
        _vm.ProposeCapacityPlanCommand.Execute(null);
        _settings.Settings.CalendarCapacityEnabled = false;
        _vm.ApplyCapacitySettings();
        _vm.ApplyCapacityPlanCommand.Execute(null);
        _vm.ProposeCapacityPlanCommand.Execute(null);
        Assert.False(_vm.CapacityEnabled);
        Assert.False(_vm.HasCapacityPlan);
        Assert.Null(_vm.DayCapacity);
        Assert.Null(card.DueDateUtc);
        Assert.Equal(90, card.DurationMinutes);
        _settings.Settings.CalendarCapacityEnabled = true;
        _vm.ApplyCapacitySettings();
        Assert.NotNull(_vm.DayCapacity);
    }

    [Fact]
    public void SourceChanges_InvalidatePreview_AndDoNotOverwriteExternalSchedule()
    {
        var card = AddCard();
        _vm.ProposeCapacityPlanCommand.Execute(null);
        card.DueDateUtc = _day.AddHours(14).ToUniversalTime();
        _kanban.Save();
        Assert.False(_vm.HasCapacityPlan);
        _vm.ApplyCapacityPlanCommand.Execute(null);
        Assert.Equal(14, card.DueDateUtc.Value.ToLocalTime().Hour);
    }

    [Fact]
    public void Polar_ApplyOffline_KeepsDurationAndDirtyQueueAfterReload()
    {
        var list = new PolarTaskList { Id = "test-list", Title = "Lista" };
        _tasks.Store.Lists.Add(list);
        var task = _tasks.CreateTask(list, "Polar pendiente", "", 3, null, PolarRecurrence.None, 0, [], 75);
        task.Dirty = false;
        _vm.ProposeCapacityPlanCommand.Execute(null);
        Assert.Contains(_vm.CapacityPlan, p => p.Slot.Item.SourceId == task.Id);
        _vm.ApplyCapacityPlanCommand.Execute(null);
        Assert.True(task.Dirty);
        Assert.Equal(75, task.DurationMinutes);
        Assert.NotNull(task.DueDateUtc);
        var saved = new PolarTaskService(_directory).Store.Tasks.Single(t => t.Id == task.Id);
        Assert.True(saved.Dirty);
        Assert.Equal(task.DueDateUtc, saved.DueDateUtc);
        Assert.Equal(75, saved.DurationMinutes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WarningPreference_OnlyAffectsWarning_NotBalance(bool warnings)
    {
        var card = AddCard(600);
        card.DueDateUtc = _day.ToUniversalTime();
        _kanban.Save();
        _settings.Settings.CalendarCapacityWarningsEnabled = warnings;
        _vm.ApplyCapacitySettings();
        Assert.True(_vm.DayCapacity!.Balance.IsOverloaded);
        Assert.Equal(warnings, _vm.DayCapacity.ShowWarning);
        Assert.Equal(600, _vm.DayCapacity.Balance.LoadMinutes);
    }

    [Fact]
    public void BlockedAndDoneCards_AreNotProposed()
    {
        var blocker = AddCard();
        var blocked = AddCard();
        blocker.Blocks.Add(blocked.Id);
        var done = new KanbanCard { Id = Guid.NewGuid().ToString(), Title = "Terminada" };
        _kanban.DefaultBoard.Columns.First(c => c.Role == CoreColumnRole.Done).Cards.Add(done);
        _kanban.Save();
        _vm.ProposeCapacityPlanCommand.Execute(null);
        Assert.Single(_vm.CapacityPlan);
        Assert.Equal(blocker.Id, _vm.CapacityPlan[0].Slot.Item.SourceId);
    }

    [Fact]
    public void Balance_IncludesLongBlocksStartedBeforeSelectedDay_RegardlessOfVisibleLayers()
    {
        var card = AddCard(3 * 24 * 60);
        card.DueDateUtc = _day.AddDays(-2).AddHours(10).ToUniversalTime();
        _kanban.Save();
        _vm.ApplyCapacitySettings();
        Assert.Equal(0, _vm.DayCapacity!.Balance.FreeMinutes);
        Assert.Equal(540, _vm.DayCapacity.Balance.LoadMinutes);
        _vm.Layers.Single(l => l.Key == CalendarAggregationService.KanbanLayerKey && l.IsToggleable).IsActive = false;
        Assert.Equal(0, _vm.DayCapacity!.Balance.FreeMinutes);
    }

    [Fact]
    public void ChangingDefaultDuration_InvalidatesPreview_AndUsesNewEstimate()
    {
        var card = AddCard();
        _vm.ProposeCapacityPlanCommand.Execute(null);
        _settings.Settings.CalendarPlannerDefaultMinutes = 45;
        _vm.ApplyCapacitySettings();
        Assert.False(_vm.HasCapacityPlan);
        _vm.ProposeCapacityPlanCommand.Execute(null);
        Assert.Equal(45, _vm.CapacityPlan.Single().Slot.Item.Minutes);
        _vm.ClearCapacityPlanCommand.Execute(null);
        Assert.Null(card.DueDateUtc);
        Assert.Null(card.DurationMinutes);
    }

    [Fact]
    public void FailedSave_RestoresUnwrittenEntity_AndClearsPreview()
    {
        var card = AddCard();
        _vm.ProposeCapacityPlanCommand.Execute(null);
        var boardPath = Path.Combine(_directory, "kanban.json");
        File.Delete(boardPath);
        Directory.CreateDirectory(boardPath);
        _vm.ApplyCapacityPlanCommand.Execute(null);
        Assert.Null(card.DueDateUtc);
        Assert.Null(card.DurationMinutes);
        Assert.False(_vm.HasCapacityPlan);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
