using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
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

/// <summary>Inicio de la mejorada: la disposición de fábrica, la del usuario y todos sus widgets.</summary>
public sealed partial class EnhancedDesignUiTests
{
    private void SeedHome(string vault)
    {
        var settings = new SettingsService(_directory);
        settings.Settings.VaultPath = vault;
        var vaultService = new VaultService(settings);

        var habits = new HabitService(vaultService);
        habits.ToggleCompletion(habits.AddHabit("Leer 20 minutos", HabitFrequency.Daily, []), DateOnly.FromDateTime(DateTime.Today));
        habits.AddHabit("Revisar la bandeja de entrada y archivar lo que ya no hace falta", HabitFrequency.Weekly, []);

        var reminders = new ReminderService(vaultService);
        reminders.Create("Enviar el informe trimestral", string.Empty, DateTime.Today.AddHours(23).ToUniversalTime(), "BellOutline");
        reminders.Create("Renovar el dominio " + new string('x', 280), string.Empty, DateTime.Today.AddDays(-3).ToUniversalTime(), "BellOutline");
        reminders.Create("Llamar a la gestoría", string.Empty, DateTime.Today.AddDays(2).AddHours(10).ToUniversalTime(), "BellOutline");

        var kanban = new KanbanService(vaultService);
        var column = kanban.DefaultBoard.Columns[0];
        for (var index = 0; index < 12; index++)
            column.Cards.Add(new KanbanCard
            {
                Id = Guid.NewGuid().ToString(), Title = $"Tarea de ejemplo {index + 1}",
                Priority = (KanbanPriority)(index % 3), DueDateUtc = DateTime.Today.AddDays(index - 2).ToUniversalTime()
            });
        kanban.Save();

        var notifications = new NotificationService(settings, vaultService);
        notifications.Push("Copia de seguridad completada", severity: NotificationSeverity.Success);
        notifications.Push("No se pudo sincronizar con Polar", severity: NotificationSeverity.Error);
    }

    private static void WriteVaultSettings(string vault, VaultSettings settings)
    {
        Directory.CreateDirectory(Path.Combine(vault, ".enki"));
        File.WriteAllText(Path.Combine(vault, ".enki", "settings.json"), JsonSerializer.Serialize(settings));
    }

    private EnhancedDashboardView Home => Assert.Single(Shown<EnhancedDashboardView>());

    private void ShowHome()
    {
        _vm.NavigateCommand.Execute(AppPage.Dashboard);
        Spin(800);
        _window.UpdateLayout();
    }

    [Theory]
    [InlineData("es-ES", "Dark", 1320, 820)]
    [InlineData("es-ES", "Light", 980, 620)]
    [InlineData("de-DE", "Dark", 980, 620)]
    [InlineData("fr-FR", "Light", 980, 620)]
    public void Home_WithoutOwnLayout_ShowsTwoColumnsWithNothingCutSideways(string language, string theme, int width, int height)
    {
        Open(width, height, language, theme, seed: SeedHome);
        ShowHome();
        var home = Home;
        Assert.True(_vm.Dashboard!.IsFactoryLayout);
        Assert.False(home.IsStacked);

        var lead = home.FindControl<ItemsControl>("Lead")!;
        var aside = home.FindControl<ItemsControl>("Aside")!;
        Assert.InRange(InWindow(lead).Width, InWindow(aside).Width * 1.8, InWindow(aside).Width * 2.2);
        Assert.False(home.FindControl<ItemsControl>("Custom")!.IsEffectivelyVisible);

        var body = InWindow(home.FindControl<ScrollViewer>("Scroller")!);
        Assert.All(home.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && button.Bounds.Width > 0),
            button => Assert.InRange(InWindow(button).Right, 0, body.Right + 0.5));
        Capture($"inicio-{language}-{theme}-{width}x{height}".ToLowerInvariant());

        var scroll = home.FindControl<ScrollViewer>("Scroller")!;
        scroll.Offset = new Vector(0, scroll.Extent.Height);
        Spin(200);
        Capture($"inicio-final-{language}-{theme}-{width}x{height}".ToLowerInvariant());
    }

    [Theory]
    [InlineData("Dark", "Square", null)]
    [InlineData("Light", "Rounded", null)]
    [InlineData("Dark", "Square", "high-contrast-dark")]
    [InlineData("Light", "Square", "high-contrast-light")]
    public void Home_InEveryLook_KeepsTheFactoryLayout(string theme, string corners, string? customTheme)
    {
        Open(1320, 820, theme: theme, corners: corners, customTheme: customTheme, seed: SeedHome);
        ShowHome();
        Assert.True(_vm.Dashboard!.IsFactoryLayout);
        Capture($"inicio-{customTheme ?? theme}-{corners}".ToLowerInvariant());
    }

    [Fact]
    public void Home_WithTheAssistantPanelOpen_StacksTheColumns()
    {
        Open(980, 620, seed: SeedHome);
        ShowHome();
        _vm.ToggleAssistantPanelCommand.Execute(null);
        Spin(600);
        _window.UpdateLayout();
        var home = Home;
        Assert.True(home.IsStacked);
        Assert.True(InWindow(home.FindControl<ItemsControl>("Aside")!).Top >= InWindow(home.FindControl<ItemsControl>("Lead")!).Bottom);
        Capture("inicio-apilado-980x620");
    }

    [Fact]
    public void Home_WithOwnLayout_KeepsItAndWritesNothing()
    {
        var saved = string.Empty;
        Open(1320, 820, seed: vault =>
        {
            SeedHome(vault);
            WriteVaultSettings(vault, new VaultSettings
            {
                DashboardSectionOrder = ["Habits", "Today", "QuickAccess"],
                DashboardHiddenSections = ["Vault"]
            });
            saved = File.ReadAllText(Path.Combine(vault, ".enki", "settings.json"));
        });
        ShowHome();

        var dashboard = _vm.Dashboard!;
        Assert.False(dashboard.IsFactoryLayout);
        Assert.Empty(dashboard.LeadSections);
        Assert.Equal(["Habits", "Today", "QuickAccess"], dashboard.Sections.Take(3).Select(section => section.Key));
        Assert.DoesNotContain(dashboard.Sections, section => section.Key == "Vault");
        Assert.True(Home.FindControl<ItemsControl>("Custom")!.IsEffectivelyVisible);
        var after = JsonSerializer.Deserialize<VaultSettings>(
            File.ReadAllText(Path.Combine(_directory, "vault", ".enki", "settings.json")))!;
        var before = JsonSerializer.Deserialize<VaultSettings>(saved)!;
        Assert.Equal(before.DashboardSectionOrder, after.DashboardSectionOrder);
        Assert.Equal(before.DashboardHiddenSections, after.DashboardHiddenSections);
        Assert.Equal(before.DashboardLayoutStyle, after.DashboardLayoutStyle);
        Capture("inicio-disposicion-propia-1320x820");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Home_WithEveryWidget_ShowsThemAllWithAndWithoutData(bool withData)
    {
        Open(1320, 2200, seed: vault =>
        {
            if (withData) SeedHome(vault);
            WriteVaultSettings(vault, new VaultSettings
            {
                DashboardSectionOrder = [.. DashboardLayoutEngine.OptionalSectionOrder],
                DashboardHiddenSections = [.. DashboardLayoutEngine.DefaultSectionOrder],
                DashboardLayoutStyle = DashboardLayoutEngine.Custom,
                DashboardGridColumns = 4
            });
        });
        ShowHome();
        var dashboard = _vm.Dashboard!;
        Assert.Equal(DashboardLayoutEngine.OptionalSectionOrder.Count, dashboard.Sections.Count);
        var home = Home;
        Assert.Equal(dashboard.Sections.Count,
            home.GetVisualDescendants().OfType<Border>().Count(border => border.Classes.Contains("home-section") && border.IsEffectivelyVisible));
        Capture($"inicio-widgets-{(withData ? "con" : "sin")}-datos");
    }

    /// <summary>Con sitio de sobra, las tarjetas llegan al margen inferior, sin desplazamiento, y ninguna ficha
    /// ni fila se sale de la suya. Accesos rápidos no se estira: su alto sobrante va a las demás.</summary>
    [Theory]
    [InlineData(1400, 860)]
    [InlineData(1900, 1070)]
    [InlineData(1900, 1400)]
    public void Home_WithRoomToSpare_FillsTheWholeHeight(int width, int height)
    {
        Open(width, height, seed: vault =>
        {
            SeedHome(vault);
            WriteVaultSettings(vault, new VaultSettings
            {
                DashboardSectionOrder = ["QuickAccess", "Sessions", "BoardTasks", "Vault", "Modules"],
                DashboardHiddenSections = ["Today", "Activity", "RecentNotes", "Habits", "Pinned", "Rediscover"],
                DashboardLayoutStyle = DashboardLayoutEngine.Custom,
                DashboardCustomLayout = new Dictionary<string, int[]>
                {
                    ["QuickAccess"] = [0, 0, 1, 6], ["Sessions"] = [1, 0, 1, 2], ["BoardTasks"] = [1, 2, 1, 4],
                    ["Vault"] = [2, 0, 1, 2], ["Modules"] = [2, 2, 1, 4]
                }
            });
        });
        ShowHome();
        AssertFillsHeight();
        var home = Home;
        var tiles = home.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("home-shortcut")).ToList();
        Assert.All(tiles, tile => Assert.True(InWindow(tile).Right <= InWindow(tile.FindAncestorOfType<TilePanel>()!).Right + 0.01));
        Assert.InRange(InWindow(tiles[0]).Height, 40, 80);

        // La ruta del almacén va en la línea de su rótulo, a la derecha.
        var path = InWindow(home.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "VaultPathText"));
        var title = InWindow(home.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Classes.Contains("home-title") && text.Text == "Almacén"));
        Assert.InRange(path.Center.Y, title.Center.Y - 2, title.Center.Y + 2);
        Assert.True(path.Left >= title.Right);

        // La barra del tablero y su porcentaje cuentan lo mismo.
        var bar = Assert.Single(home.GetVisualDescendants().OfType<SegmentBar>());
        var done = bar.Children.Single(part => part.Classes.Contains("done"));
        Assert.InRange(done.Bounds.Width / bar.Bounds.Width * 100, _vm.Dashboard!.BoardProgressPercent - 1.5, _vm.Dashboard.BoardProgressPercent + 1.5);
        Capture($"inicio-alto-completo-{width}x{height}");
    }

    [Fact]
    public void Home_WithTwelveWidgets_FillsTheWholeHeight()
    {
        Open(1900, 1400, seed: vault =>
        {
            SeedHome(vault);
            WriteVaultSettings(vault, new VaultSettings
            {
                DashboardSectionOrder =
                [
                    "Week", "Writing", "Alerts", "DailyNote", "HabitWeek", "HabitStreaks",
                    "Upcoming", "QuickCreate", "Throughput", "Polar", "GraphHubs", "SavedViews"
                ],
                DashboardHiddenSections = [.. DashboardLayoutEngine.DefaultSectionOrder],
                DashboardLayoutStyle = DashboardLayoutEngine.Custom
            });
        });
        ShowHome();
        AssertFillsHeight();
        Capture("inicio-doce-widgets");
    }

    private void AssertFillsHeight()
    {
        var scroller = Home.FindControl<ScrollViewer>("Scroller")!;
        Assert.True(scroller.Extent.Height <= scroller.Viewport.Height + 0.5,
            $"Contenido de {scroller.Extent.Height:0.#} en {scroller.Viewport.Height:0.#}.");
        var cards = Home.GetVisualDescendants().OfType<Border>()
            .Where(border => border.Classes.Contains("home-section") && border.IsEffectivelyVisible).ToList();
        Assert.InRange(cards.Max(card => InWindow(card).Bottom), InWindow(scroller).Bottom - 18, InWindow(scroller).Bottom - 14);
    }

    private Button[] HomeButtons(string style) => Home.GetVisualDescendants().OfType<Button>()
        .Where(button => button.Classes.Contains(style) && button.IsEffectivelyVisible && button.Bounds.Width > 0).ToArray();

    private static void SeedInteractive(string vault, Action<string> seed)
    {
        seed(vault);
        WriteVaultSettings(vault, new VaultSettings
        {
            DashboardSectionOrder = ["Sessions", "BoardTasks", "Week", "Modules"],
            DashboardHiddenSections = ["QuickAccess", "Vault", "Today", "Activity", "RecentNotes", "Habits", "Pinned", "Rediscover"],
            DashboardLayoutStyle = DashboardLayoutEngine.Custom
        });
    }

    /// <summary>Lo que se pulsa es cada fila, tarjeta o día, nunca el cuerpo entero de una sección, y lleva a
    /// lo suyo.</summary>
    [Fact]
    public void Home_ClickableParts_AreSingleItemsAndOpenThem()
    {
        Open(1400, 860, seed: vault => SeedInteractive(vault, SeedHome));
        ShowHome();
        var dashboard = _vm.Dashboard!;

        var sessions = HomeButtons("list-row").Where(button => button.DataContext is SessionBreakdownItemViewModel).ToArray();
        Assert.NotEmpty(sessions);
        Assert.All(HomeButtons("list-row"), button => Assert.IsNotType<DashboardViewModel>(button.DataContext));

        foreach (var (button, name) in new[] { (sessions[0], "sesion"), (HomeButtons("home-task")[0], "tarea"), (HomeButtons("home-daycolumn")[2], "dia") })
        {
            var area = InWindow(button);
            _window.MouseMove(new Point(area.Right - 6, area.Center.Y));
            Spin(150);
            Assert.True(button.IsPointerOver);
            Assert.Single(Home.GetVisualDescendants().OfType<Button>(), candidate => candidate.IsPointerOver);
            var card = InWindow(button.GetVisualAncestors().OfType<Border>().First(border => border.Classes.Contains("home-section")));
            Assert.True(area.Left > card.Left && area.Right < card.Right && area.Bottom < card.Bottom);
            Capture($"inicio-puntero-{name}");
        }

        var day = (DashboardDayBarViewModel)HomeButtons("home-daycolumn")[2].DataContext!;
        dashboard.OpenWeekDayCommand.Execute(day);
        Assert.Same(_vm.Calendar, _vm.CurrentPage);
        Assert.Equal(day.Date, DateOnly.FromDateTime(_vm.Calendar!.ReferenceDate));

        var row = (SessionBreakdownItemViewModel)sessions[0].DataContext!;
        dashboard.OpenSessionCommand.Execute(row);
        Assert.Same(_vm.Notes, _vm.CurrentPage);
        Assert.Equal(row.SessionId, _vm.Notes!.SelectedSessionOption?.Session?.Id);

        ShowHome();
        var task = HomeButtons("home-task")[0];
        var title = ((KanbanCardViewModel)task.DataContext!).Title;
        var point = InWindow(task).Center;
        _window.MouseDown(point, MouseButton.Left);
        _window.MouseUp(point, MouseButton.Left);
        Spin(300);
        Assert.Same(_vm.Kanban, _vm.CurrentPage);
        Assert.Equal(title, _vm.Kanban!.CardDetail?.Title);
    }

    /// <summary>La ayuda que repite un nombre solo sale si el nombre está recortado.</summary>
    [Fact]
    public void Home_TipOnAName_OpensOnlyWhenItIsTrimmed()
    {
        Open(980, 620, seed: SeedHome);
        ShowHome();
        var names = Home.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.Classes.Contains("home-name") && text.IsEffectivelyVisible && ToolTip.GetTip(text) is not null).ToList();
        var whole = names.First(text => text.Text == "Enviar el informe trimestral");
        var trimmed = names.First(text => text.Text!.StartsWith("Renovar el dominio", StringComparison.Ordinal));
        Assert.False(TrimmedTip.IsTrimmed(whole));
        Assert.True(TrimmedTip.IsTrimmed(trimmed));

        ToolTip.SetIsOpen(whole, true);
        Assert.False(ToolTip.GetIsOpen(whole));
        ToolTip.SetIsOpen(trimmed, true);
        Assert.True(ToolTip.GetIsOpen(trimmed));
        ToolTip.SetIsOpen(trimmed, false);
    }

    [Fact]
    public void Home_ByKeyboard_ReachesARowWithVisibleFocusAndOpensIt()
    {
        Open(1320, 820, seed: SeedHome);
        ShowHome();
        var home = Home;
        var row = home.GetVisualDescendants().OfType<Button>()
            .First(button => button.Classes.Contains("list-row") && button.IsEffectivelyVisible);
        Assert.True(row.Focus(NavigationMethod.Tab));
        Capture("inicio-foco-1320x820");
        Press(Key.Tab);
        Assert.Contains(home, Assert.IsAssignableFrom<Control>(_window.FocusManager!.GetFocusedElement())
            .GetVisualAncestors().OfType<Control>());

        Assert.True(row.Focus(NavigationMethod.Tab));
        Press(Key.Enter);
        Assert.Same(_vm.Calendar, _vm.CurrentPage);
    }

    [Fact]
    public void WidgetPreviewInSettings_UsesTheEnhancedHome()
    {
        Open(1320, 820, seed: SeedHome);
        ShowHome();
        var section = _vm.Dashboard!.Sections.First(item => item.Key == "Today");
        var host = new DashboardWidgetPreviewHost { Dashboard = _vm.Dashboard, Section = section };
        Assert.IsType<EnhancedDashboardView>(host.Child);
    }
}
