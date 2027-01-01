using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using enki.Controls;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Recordatorios, Hábitos, Estadísticas, Notificaciones y Papelera (fase 6e) en la mejorada: una
/// fila de cabecera a 980 × 620, los registros con la fecha en el margen de 64 px y ninguna acción de la
/// predeterminada perdida por el camino.</summary>
public sealed partial class EnhancedDesignUiTests
{
    private void SeedActivity(string vault)
    {
        var settings = new SettingsService(Path.Combine(_directory, "seed"));
        settings.Settings.VaultPath = vault;
        var vaultService = new VaultService(settings);

        var habits = new HabitService(vaultService);
        var habit = habits.AddHabit("Leer veinte páginas", HabitFrequency.Daily, []);
        habits.ToggleCompletion(habit, DateOnly.FromDateTime(DateTime.Today).AddDays(-1));

        var reminders = new ReminderService(vaultService);
        var noon = DateTime.Today.AddHours(12).ToUniversalTime();
        reminders.Create("Enviar el informe", "Con las cifras cerradas.", noon.AddDays(-30), "BellRingOutline");
        reminders.Create(new string('r', 300), new string('d', 240), noon.AddDays(5), "Star",
            recurrence: PolarRecurrence.Weekly);
        var gone = reminders.Create("Recordatorio borrado", "", noon.AddDays(3), "BellRingOutline");
        reminders.Delete(gone.Id);

        var notifications = new NotificationService(settings, vaultService);
        notifications.Push("Copia creada", "Se ha guardado una copia del almacén.", NotificationSeverity.Success);
        notifications.Push(new string('n', 300), new string('m', 400), NotificationSeverity.Error);

        var note = vaultService.CreateNote("Borrador", initialContent: "Primer párrafo.");
        vaultService.DeleteNote(note);
        var source = Path.Combine(_directory, "presupuesto.txt");
        File.WriteAllText(source, "contenido");
        vaultService.ImportFile(source);
        vaultService.DeleteFile(vaultService.GetFiles().First(file => file.FullPath.EndsWith("presupuesto.txt")));

        var kanban = new KanbanService(vaultService);
        kanban.DefaultBoard.TrashedCards.Add(new KanbanTrashedCard
        {
            Card = new KanbanCard { Id = "c1", Title = "Preparar la reunión" }, ColumnId = "col-1", ColumnTitle = "En marcha"
        });
        kanban.Save();

        var polar = new PolarTaskService(vaultService);
        var list = polar.CreateList("Casa", "ic_list", "#22A06B", false);
        polar.DeleteTask(polar.CreateTask(list, "Comprar pan", "", 1, null, PolarRecurrence.None, 0, []));
        polar.DeleteList(list);

        var sessions = new SessionService(vaultService);
        sessions.Delete(sessions.Create("Viaje"));
        vaultService.DeleteFolder(VaultService.CreateFolder(vault, "Carpeta antigua"));
    }

    private static readonly AppPage[] ActivityPages =
        [AppPage.Reminders, AppPage.Habits, AppPage.Statistics, AppPage.Notifications, AppPage.Trash];

    [Theory]
    [InlineData("es-ES")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void Activity_AtTheMinimumWindow_EveryHeaderIsOneRow(string language)
    {
        Open(980, 620, language, seed: SeedActivity);
        var strip = Assert.Single(Shown<EnhancedTopStrip>());
        foreach (var page in ActivityPages)
        {
            Show(page);
            var bar = Assert.Single(Shown<Border>(), border => border.Classes.Contains("section-header"));
            Assert.Equal(48, bar.Bounds.Height);

            var actions = bar.GetVisualDescendants().OfType<Control>()
                .Where(control => control is Button or SearchBox or RadioButton && control.IsEffectivelyVisible
                    && control.FindAncestorOfType<TextBox>() is null)
                .ToList();
            Assert.NotEmpty(actions);
            var ordered = actions.OrderBy(action => InWindow(action).Left).ToList();
            Assert.All(ordered, action =>
            {
                Assert.InRange(InWindow(action).Right, 0, InWindow(bar).Right + 0.5);
                Assert.InRange(InWindow(action).Center.Y, InWindow(bar).Top, InWindow(bar).Bottom);
            });
            foreach (var (left, right) in ordered.Zip(ordered.Skip(1)))
                Assert.True(InWindow(left).Right <= InWindow(right).Left + 1.5, $"{page}: {left} pisa {right}");
            // Como mucho una acción llena.
            Assert.InRange(Shown<Button>().Count(button => button.Classes.Contains("pill-primary")), 0, 1);

            // Cabecera y filtros, en menos de 100 px.
            var filters = Shown<Border>().SingleOrDefault(border => border.Classes.Contains("record-bar"));
            Assert.InRange(InWindow(filters ?? bar).Bottom - InWindow(strip).Bottom, 1, 99.5);
        }
    }

    [Fact]
    public void Activity_DatesSitInTheMarginUnderTheTitle()
    {
        Open(980, 620, seed: SeedActivity);
        foreach (var page in new[] { AppPage.Reminders, AppPage.Notifications, AppPage.Trash })
        {
            Show(page);
            var title = Assert.Single(Shown<TextBlock>(), text => text.Classes.Contains("page-title"));
            var dates = Shown<TextBlock>().Where(text => text.Classes.Contains("list-row-gutter")).ToList();
            Assert.NotEmpty(dates);
            Assert.All(dates, date =>
            {
                Assert.InRange(InWindow(date).Left - InWindow(title).Left, -0.5, 0.5);
                Assert.Equal(64, date.Bounds.Width);
            });
        }
    }

    [Theory]
    [InlineData(AppPage.Reminders)]
    [InlineData(AppPage.Notifications)]
    [InlineData(AppPage.Habits)]
    [InlineData(AppPage.Trash)]
    public void Activity_InAWideWindow_TheRecordsReachTheEndOfTheHeader(AppPage page)
    {
        Open(1640, 970, seed: SeedActivity);
        Show(page);
        // La acción de la cabecera y las filas acaban en el mismo borde.
        var bar = Assert.Single(Shown<Border>(), border => border.Classes.Contains("section-header"));
        var rows = Shown<Border>().Where(border => border.Classes.Contains("record-row")).ToList();
        Assert.NotEmpty(rows);
        Assert.All(rows, row => Assert.InRange(InWindow(bar).Right - InWindow(row).Right, 15.5, 16.5));
        Capture($"{page}-1640x970".ToLowerInvariant());
    }

    private List<ICommand?> VisibleCommands<TView>() where TView : Control =>
        Assert.Single(Shown<TView>()).GetVisualDescendants().OfType<Button>()
            .Where(button => button.IsEffectivelyVisible).Select(button => button.Command).ToList();

    [Fact]
    public void Reminders_KeepEveryActionOfTheDefaultScreen()
    {
        Open(980, 620, seed: SeedActivity);
        Show(AppPage.Reminders);
        var reminders = _vm.Reminders!;
        var commands = VisibleCommands<EnhancedRemindersPage>();

        Assert.Contains(reminders.OpenCreateEditorCommand, commands);
        Assert.Contains(reminders.OpenDetailCommand, commands);
        Assert.Contains(reminders.ToggleCompletedCommand, commands);
        var header = Assert.Single(Shown<EnhancedRemindersPage>()).GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("section-header"));
        AssertMenuOffers(header, reminders.MarkAllReadCommand, reminders.RequestClearAllCommand);
        Assert.Equal(["Todos", "Pendientes", "Vencidos", "Completados"],
            Shown<RadioButton>().Where(radio => radio.GroupName == "RemindersFilter").Select(radio => radio.Content));
    }

    [Fact]
    public void Notifications_KeepEveryActionOfTheDefaultScreen()
    {
        Open(980, 620, seed: SeedActivity);
        Show(AppPage.Notifications);
        var notifications = _vm.Notifications!;
        var commands = VisibleCommands<EnhancedNotificationsPage>();

        Assert.Contains(notifications.MarkAllReadCommand, commands);
        Assert.Contains(notifications.OpenDetailCommand, commands);
        var header = Assert.Single(Shown<EnhancedNotificationsPage>()).GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("section-header"));
        AssertMenuOffers(header, notifications.RequestClearAllCommand);

        // Sin nada por leer, el botón de marcar sobra.
        notifications.MarkAllReadCommand.Execute(null);
        Spin(300);
        Assert.DoesNotContain(notifications.MarkAllReadCommand, VisibleCommands<EnhancedNotificationsPage>());
    }

    [Fact]
    public void Habits_KeepEveryActionAndShowTenWeeksInColumnsOfSeven()
    {
        Open(980, 620, seed: SeedActivity);
        Show(AppPage.Habits);
        var habits = _vm.Habits!;
        var commands = VisibleCommands<EnhancedHabitsPage>();

        Assert.Contains(habits.NewHabitCommand, commands);
        Assert.Contains(habits.ToggleTodayCommand, commands);
        Assert.Contains(habits.EditHabitCommand, commands);
        Assert.Contains(habits.RequestArchiveHabitCommand, commands);

        var cells = Shown<Border>().Where(border => border.Classes.Contains("habit-cell")).Select(InWindow).ToList();
        Assert.Equal(70, cells.Count);
        Assert.Equal(10, cells.Select(cell => cell.Left).Distinct().Count());
        Assert.Equal(7, cells.Select(cell => cell.Top).Distinct().Count());
    }

    [Fact]
    public void Trash_KeepsEveryActionOfTheDefaultScreen()
    {
        Open(980, 620, seed: SeedActivity);
        Show(AppPage.Trash);
        var trash = _vm.Trash!;
        var commands = VisibleCommands<EnhancedTrashPage>();

        ICommand[] expected =
        [
            trash.RequestEmptyTrashCommand,
            trash.RestoreCommand, trash.RequestDeleteForeverCommand, trash.RequestEmptyDocumentsCommand,
            trash.RestoreFileCommand, trash.RequestDeleteFileForeverCommand, trash.RequestEmptyFilesCommand,
            trash.RestoreTaskCommand, trash.RequestDeleteTaskForeverCommand, trash.RequestEmptyTasksCommand,
            trash.RestorePolarListCommand, trash.RequestDeletePolarListForeverCommand,
            trash.RestorePolarTaskCommand, trash.RequestDeletePolarTaskForeverCommand, trash.RequestEmptyPolarTasksCommand,
            trash.RestoreReminderCommand, trash.RequestEmptyRemindersCommand,
            trash.RestoreFolderCommand, trash.RequestDeleteFolderForeverCommand,
            trash.RestoreSessionCommand, trash.RequestDeleteSessionForeverCommand,
        ];
        Assert.All(expected, command => Assert.Contains(command, commands));
        // Las tarjetas de la predeterminada no se cuelan.
        Assert.DoesNotContain(Shown<Border>(), border => border.Classes.Contains("trash-card"));
    }

    [Fact]
    public void Statistics_SectionsFoldAndFiguresHaveNoBoxEach()
    {
        Open(980, 620, seed: SeedActivity);
        Show(AppPage.Statistics);
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (!_vm.Statistics!.HasEnoughData && DateTime.UtcNow < deadline) Spin(100);
        Spin(300);
        var page = Assert.Single(Shown<EnhancedStatisticsPage>());

        Assert.Equal(6, page.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("stats-section")));
        Assert.DoesNotContain(Shown<Border>(), border => border.Classes.Contains("stat-card") || border.Classes.Contains("card"));

        var section = _vm.Statistics.PulseSection;
        var toggle = Shown<Button>().First(button => button.Command == section.ToggleCommand);
        var tiles = Shown<TilePanel>().Count();
        section.ToggleCommand.Execute(null);
        Spin(300);
        Assert.True(toggle.IsEffectivelyVisible);
        Assert.Equal(tiles - 1, Shown<TilePanel>().Count());
        section.ToggleCommand.Execute(null);
    }

    [Theory]
    [InlineData(AppPage.Reminders)]
    [InlineData(AppPage.Notifications)]
    public void Activity_ARecordOpensFromTheKeyboard(AppPage page)
    {
        Open(980, 620, seed: SeedActivity);
        Show(page);
        Assert.Single(Shown<SearchBox>()).Focus(NavigationMethod.Tab);

        // Desde la búsqueda, con el tabulador se llega al primer registro.
        Button? row = null;
        for (var i = 0; i < 20 && row is null; i++)
        {
            Press(Key.Tab, PhysicalKey.Tab);
            if (_window.FocusManager!.GetFocusedElement() is Button focused && focused.Classes.Contains("record"))
                row = focused;
        }
        Assert.NotNull(row);

        Press(Key.Enter, PhysicalKey.Enter);
        Assert.NotNull(page == AppPage.Reminders ? (object?)_vm.Reminders!.Detail : _vm.Notifications!.Detail);
    }
}
