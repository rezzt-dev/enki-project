using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;

namespace enki.UITests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class CalendarCapacityUiTests
{
    [Theory]
    [InlineData(980, 620)]
    [InlineData(1400, 900)]
    public void Calendar_PreviewSelectionAndDisabledState_WorkInRealView(int width, int height)
    {
        HeadlessApp.EnsureInitialized();
        var directory = Path.Combine(Path.GetTempPath(), "enki-capacity-ui-" + Guid.NewGuid().ToString("N"));
        Window? window = null;
        try
        {
            var settings = new SettingsService(directory);
            var kanban = new KanbanService(directory);
            foreach (var column in kanban.AllColumns) column.Cards.Clear();
            kanban.DefaultBoard.Columns.First(c => c.Role != CoreColumnRole.Done).Cards.Add(
                new KanbanCard { Id = "preview", Title = "Preparar la reunión y revisar el diseño", DurationMinutes = 45 });
            var auth = new PolarAuthService(settings);
            var polar = new PolarTaskService(directory);
            var reminders = new ReminderService(directory);
            var colors = new CalendarLayerColorService(kanban, polar, auth, settings);
            var vm = new CalendarViewModel(new CalendarAggregationService(kanban, polar, reminders, auth, colors),
                colors, kanban, polar, reminders, auth, settings, new NotificationService(settings, directory), _ => { });
            vm.SelectMiniDayCommand.Execute(new CalendarMiniDayViewModel(DateTime.Today.AddDays(7), true, false, false, false));
            vm.SetViewCommand.Execute(width == 980 ? CalendarViewMode.Day : CalendarViewMode.Week);
            Assert.All(vm.WeekColumns, column => Assert.NotNull(column.Capacity));
            var view = new CalendarView { DataContext = vm };
            window = new Window { Content = view, Width = width, Height = height };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var panel = view.FindControl<StackPanel>("CapacityPanel")!;
            Assert.True(panel.IsEffectivelyVisible);
            Assert.True(panel.Bounds.Width > 100);
            var propose = view.FindControl<Button>("ProposeCapacityPlanButton")!;
            var position = propose.TranslatePoint(default, window);
            Assert.NotNull(position);
            Assert.True(position!.Value.Y < height, "La acción principal debe quedar visible sin desplazar el panel.");
            view.FindControl<Button>("ProposeCapacityPlanButton")!.Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();
            var checkbox = view.GetVisualDescendants().OfType<CheckBox>()
                .Single(c => c.DataContext is CalendarPlanEntryViewModel);
            var apply = view.FindControl<Button>("ApplyCapacityPlanButton")!;
            Assert.True(apply.IsEffectivelyEnabled);
            checkbox.IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            Assert.False(apply.IsEffectivelyEnabled);
            checkbox.IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(apply.IsEffectivelyEnabled);
            Assert.Null(kanban.FindCardLocation("preview")!.Card.DueDateUtc);
            if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is { Length: > 0 } preview)
            {
                Directory.CreateDirectory(preview);
                using var bitmap = new RenderTargetBitmap(new PixelSize(width, height));
                bitmap.Render(window);
                bitmap.Save(Path.Combine(preview, $"capacity-{width}.png"), PngBitmapEncoderOptions.Default);
            }
            settings.Settings.CalendarCapacityEnabled = false;
            vm.ApplyCapacitySettings();
            Dispatcher.UIThread.RunJobs();
            Assert.False(panel.IsEffectivelyVisible);
            Assert.False(vm.HasCapacityPlan);
        }
        finally
        {
            window?.Close();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
