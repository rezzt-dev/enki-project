using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Calendario en la interfaz mejorada (fase 6c): a 980 × 620 ningún chip del mes se corta y la agenda
/// lleva la hora en el margen.</summary>
public sealed partial class EnhancedDesignUiTests
{
    // Un día que aún no ha llegado: un recordatorio vencido saltaría y dejaría el calendario.
    private static readonly DateTime s_busyDay = DateTime.Today.AddDays(10);

    private static void SeedBusyDay(string vault)
    {
        // Los ajustes, aparte y dentro de la carpeta de la prueba: solo sirven para abrir este almacén.
        var settings = new SettingsService(Path.Combine(Path.GetDirectoryName(vault)!, "seed"));
        settings.Settings.VaultPath = vault;
        var reminders = new ReminderService(new VaultService(settings));
        foreach (var index in Enumerable.Range(1, 6))
            reminders.Create($"Aviso {index}", "", s_busyDay.AddHours(8 + index).ToUniversalTime(), "ic_notifications");
    }

    [Theory]
    [InlineData(980, 620)]
    [InlineData(1320, 820)]
    public void Calendar_MonthShowsOnlyWholeChips(int width, int height)
    {
        Open(width, height, seed: SeedBusyDay);
        Show(AppPage.Calendar);
        var calendar = _vm.Calendar!;
        calendar.SetViewCommand.Execute(CalendarViewMode.Month);
        while (calendar.ReferenceDate.Month != s_busyDay.Month) calendar.NextPeriodCommand.Execute(null);
        Spin(400);
        _window.UpdateLayout();

        var busy = calendar.Days.Single(day => day.Date == s_busyDay);
        Assert.Equal(6, busy.VisibleItems.Count + busy.OverflowCount);
        Assert.NotEmpty(busy.VisibleItems);

        var chips = Shown<ToggleButton>().Where(b => b.Classes.Contains("calendar-chip") && b.IsEffectivelyVisible
            || b.Classes.Contains("calendar-overflow-trigger") && b.IsEffectivelyVisible).ToList();
        Assert.NotEmpty(chips);
        Assert.All(chips, chip =>
        {
            var cell = chip.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("calendar-month-cell"));
            Assert.InRange(InWindow(chip).Bottom, 0, InWindow(cell).Bottom + 0.5);
        });
    }

    [Fact]
    public void Calendar_AgendaKeepsTheTimeInTheGutter()
    {
        Open(980, 620, seed: SeedBusyDay);
        Show(AppPage.Calendar);
        Assert.Single(Shown<EnhancedCalendarView>());
        _vm.Calendar!.SetViewCommand.Execute(CalendarViewMode.Agenda);
        Spin(400);
        _window.UpdateLayout();

        var card = Shown<ToggleButton>().First(b => b.Classes.Contains("calendar-agenda-card")
            && b.DataContext is CalendarItemViewModel item && item.Title.StartsWith("Aviso", StringComparison.Ordinal));
        var time = card.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Text?.Contains(':') == true);
        var title = card.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text?.StartsWith("Aviso", StringComparison.Ordinal) == true);
        Assert.InRange(InWindow(time).Right, InWindow(card).Left, InWindow(card).Left + 64.5);
        Assert.True(InWindow(title).Left >= InWindow(card).Left + 64);
    }
}
