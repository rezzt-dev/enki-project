using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Kanban y tareas de Polar en la interfaz mejorada (fase 6d): cabecera de una fila, una sola acción
/// rellena, «Añadir tarjeta» junto a la última y alternativa de teclado al arrastre.</summary>
public sealed partial class EnhancedDesignUiTests
{
    private static Action<string> SeedBoard(int pending, bool busy = false) => vault =>
    {
        var settings = new SettingsService(Path.Combine(Path.GetDirectoryName(vault)!, "seed"));
        settings.Settings.VaultPath = vault;
        var vaultService = new VaultService(settings);
        var kanban = new KanbanService(vaultService);
        var columns = kanban.DefaultBoard.Columns;
        foreach (var column in columns) column.Cards.Clear();
        for (var i = 1; i <= pending; i++)
            columns[0].Cards.Add(new KanbanCard
            {
                Id = $"c{i}",
                Title = i == 3 ? new string('a', 300) : $"Tarjeta {i}",
                DueDateUtc = i == 1 ? DateTime.UtcNow.AddDays(3) : i == 2 && busy ? DateTime.UtcNow.AddDays(-3) : null,
                Priority = i == 2 && busy ? KanbanPriority.High : KanbanPriority.Medium,
                Links = i == 1 ? ["https://example.com"] : [],
                Tags = i <= 2 ? ["almacén", "dirección", "finanzas", "informe"] : [],
            });
        columns[1].Cards.Add(new KanbanCard { Id = "p", Title = "En marcha" });
        if (busy) columns[2].Cards.Add(new KanbanCard { Id = "a", Title = "Vieja", ArchivedAtUtc = DateTime.UtcNow });
        kanban.Save();

        var tasks = new PolarTaskService(vaultService);
        var list = tasks.CreateList("casa", "ic_list", "#22A06B", false);
        tasks.CreateTask(list, "comprar pan", "", 1, null, PolarRecurrence.None, 0, []);
    };

    private KanbanViewModel OpenBoard(int width = 980, int height = 620, string language = "es-ES",
        int pending = 3, string orientation = "Vertical", bool busy = false)
    {
        Open(width, height, language, seed: SeedBoard(pending, busy));
        Show(AppPage.Kanban);
        var kanban = _vm.Kanban!;
        kanban.BoardOrientation = Enum.Parse<KanbanBoardOrientation>(orientation);
        kanban.IsTaskManagementUnlocked = true;
        Spin(400);
        _window.UpdateLayout();
        return kanban;
    }

    private Button CardButton(string title) => Shown<Button>()
        .Single(b => b.Classes.Contains("kanban-card") && b.DataContext is KanbanCardViewModel card && card.Title == title);

    private Button[] Filled() => Assert.Single(Shown<EnhancedKanbanView>()).GetVisualDescendants().OfType<Button>()
        .Where(b => b.IsEffectivelyVisible && b.Classes.Contains("pill-primary")).ToArray();

    private void PressWithControl(Key key)
    {
        _window.KeyPress(key, RawInputModifiers.Control, PhysicalKey.None, null);
        _window.KeyRelease(key, RawInputModifiers.Control, PhysicalKey.None, null);
        Spin(300);
        _window.UpdateLayout();
    }

    [Theory]
    [InlineData("es-ES")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void Board_HeaderIsOneRow_WithOneFilledAction_AndWholeColumnNames(string language)
    {
        OpenBoard(language: language);

        var header = Assert.Single(Shown<Border>(), b => b.Classes.Contains("section-header")
            && b.FindAncestorOfType<EnhancedKanbanView>() is not null);
        Assert.Equal(48, header.Bounds.Height);
        Assert.Equal("AddColumnButton", Assert.Single(Filled()).Name);
        Capture($"kanban-{language}");
        var names = Shown<TextBlock>().Where(t => t.Classes.Contains("kanban-column-title")).ToList();
        Assert.Equal(3, names.Count);
        Assert.All(names, name => Assert.False(name.TextLayout.TextLines[0].HasCollapsed, name.Text));

        // La cuarta línea de datos no se corta: todo queda dentro de su tarjeta.
        var card = CardButton("Tarjeta 1");
        Assert.All(card.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible),
            text => Assert.True(InWindow(text).Right <= InWindow(card).Right + 0.5, text.Text));
    }

    /// <summary>§13: menos de 100 px de cabecera sobre el contenido, también con etiquetas.</summary>
    [Theory]
    [InlineData("es-ES", 980, 620)]
    [InlineData("de-DE", 980, 620)]
    [InlineData("fr-FR", 980, 620)]
    [InlineData("es-ES", 1320, 820)]
    public void Board_WithTags_StaysUnderTheHeaderBudget(string language, int width, int height)
    {
        var kanban = OpenBoard(width, height, language, busy: true);
        // Con un filtro puesto aparece además «Limpiar»: es el peor caso de la barra.
        kanban.ToggleQuickFilterCommand.Execute(KanbanQuickFilter.HighPriority);
        Spin(300);
        _window.UpdateLayout();
        Capture($"kanban-barra-{language}-{width}");

        var page = Assert.Single(Shown<EnhancedKanbanView>());

        // Toda la barra en una línea: mismo borde superior y mismo alto, etiquetas incluidas.
        var search = Assert.Single(Shown<TextBox>(), t => t.Name == "KanbanSearchBox");
        var controls = search.FindAncestorOfType<Grid>()!.FindAncestorOfType<Grid>()!.FindAncestorOfType<Grid>()!
            .GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && b.Bounds.Width > 24 && InWindow(b).Top >= 0)
            .Cast<Control>().Prepend(search).ToList();
        Assert.True(controls.Count >= 6);
        Assert.All(controls, control =>
        {
            Assert.Equal(InWindow(search).Top, InWindow(control).Top, 0.5);
            Assert.Equal(32, control.Bounds.Height, 0.5);
        });

        var lane = Shown<Border>().First(b => b.Classes.Contains("kanban-column"));
        Assert.True(InWindow(lane).Top - InWindow(page).Top <= 100,
            $"{InWindow(lane).Top - InWindow(page).Top} px sobre los carriles");
        var button = page.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "BoardTagsButton");
        var inline = page.GetVisualDescendants().OfType<TagFilterView>().Single(t => t.Name == "BoardTagFilter");
        Assert.Equal(width < 1100, button.IsEffectivelyVisible);
        if (width < 1100) Assert.InRange(button.Bounds.Width, 32, 80);
        Assert.Equal(width >= 1100, inline.IsEffectivelyVisible);
    }

    [Fact]
    public void Board_TagsButton_FiltersWithTheKeyboard()
    {
        var kanban = OpenBoard();
        var button = Shown<Button>().Single(b => b.Name == "BoardTagsButton");
        Assert.True(button.Focus(NavigationMethod.Tab));

        Press(Key.Enter);
        Spin(300);
        var chip = Assert.IsType<ToggleButton>(Focused);
        Press(Key.Space);
        Spin(300);
        Assert.Equal(1, kanban.TagFilter.SelectedCount);
        Assert.Equal((string)chip.Content!, Assert.Single(kanban.TagFilter.SelectedTags));
        Capture("kanban-etiquetas");

        Press(Key.Escape);
        Spin(300);
        Assert.False(button.Flyout!.IsOpen);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(500)]
    public void Board_AddCard_StaysAtTheBottomOfEachColumn(int pending)
    {
        OpenBoard(pending: pending);

        var lanes = Shown<Border>().Where(b => b.Classes.Contains("kanban-column")).ToList();
        Assert.Equal(3, lanes.Count);
        Assert.All(lanes, lane =>
        {
            var add = lane.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("kanban-add-card"));
            Assert.True(add.IsEffectivelyVisible);
            Assert.InRange(InWindow(lane).Bottom - InWindow(add).Bottom, 0, 16);
        });
    }

    [Theory]
    [InlineData(3)]
    [InlineData(500)]
    public void Board_AddCard_StaysAtTheRightOfEachRow(int pending)
    {
        OpenBoard(pending: pending, orientation: "Horizontal");

        var lanes = Shown<Border>().Where(b => b.Classes.Contains("kanban-column")).ToList();
        Assert.NotEmpty(lanes);
        Assert.All(lanes, lane =>
        {
            var add = lane.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("lane-add"));
            Assert.True(add.IsEffectivelyVisible);
            Assert.InRange(InWindow(lane).Right - InWindow(add).Right, 0, 16);
        });
        Capture($"kanban-horizontal-{pending}");
    }

    [Theory]
    [InlineData("Vertical", Key.Down, Key.Right)]
    [InlineData("Horizontal", Key.Right, Key.Down)]
    public void Board_ControlArrows_MoveTheFocusedCard(string orientation, Key later, Key nextColumn)
    {
        var kanban = OpenBoard(orientation: orientation);
        Assert.True(CardButton("Tarjeta 1").Focus(NavigationMethod.Tab));

        PressWithControl(later);
        Assert.Equal("c1", kanban.Columns[0].Cards[1].Card.Id);
        AssertFocusOn("c1");

        // La segunda pulsación llega porque el foco sobrevive a la recarga que sigue al guardado.
        PressWithControl(nextColumn);
        Assert.Equal("c1", kanban.Columns[1].Cards[^1].Card.Id);
        AssertFocusOn("c1");
    }

    private void AssertFocusOn(string id)
    {
        Spin(800);
        _window.UpdateLayout();
        Assert.Equal(id, Assert.IsType<KanbanCardViewModel>(Assert.IsType<Button>(Focused).DataContext).Card.Id);
    }

    [Fact]
    public void Board_CardMenu_OffersTheMoves()
    {
        var kanban = OpenBoard();
        var button = CardButton("Tarjeta 2");
        button.Focus(NavigationMethod.Tab);

        button.RaiseEvent(new ContextRequestedEventArgs());
        Spin(300);
        var moves = button.ContextMenu!.Items.OfType<MenuItem>().Where(item => item.InputGesture is not null).ToList();
        Assert.Equal(["Mover antes", "Mover después", "Mover a la columna anterior", "Mover a la columna siguiente"],
            moves.Select(item => (string)item.Header!));
        moves[0].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        button.ContextMenu.Close();
        Assert.Equal("c2", kanban.Columns[0].Cards[0].Card.Id);
        AssertFocusOn("c2");
    }

    [Fact]
    public void Board_DetailAndEditor_ShareTheSameDialog()
    {
        var kanban = OpenBoard();
        var card = kanban.Columns[0].Cards[0];
        Border Sheet() => Assert.Single(Shown<Border>(), b => b.Classes.Contains("kanban-sheet"));

        kanban.OpenCardDetailCommand.Execute(card);
        Spin(400);
        _window.UpdateLayout();
        var detail = InWindow(Sheet());
        kanban.CloseCardDetailCommand.Execute(null);
        kanban.OpenEditCardCommand.Execute(card);
        Spin(400);
        _window.UpdateLayout();

        Assert.Equal(640, detail.Width);
        Assert.Equal(detail.Width, InWindow(Sheet()).Width);
        Assert.Equal(detail.X, InWindow(Sheet()).X);
    }

    [Fact]
    public void Tasks_HaveOneFilledAction_InEachView()
    {
        var kanban = OpenBoard();
        kanban.DisplayMode = KanbanDisplayMode.TaskManagement;
        kanban.TaskManagement.SetViewModeCommand.Execute("Home");
        Spin(400);
        _window.UpdateLayout();
        Assert.Equal("NewListButton", Assert.Single(Filled()).Name);
        Capture("tareas-inicio");

        kanban.TaskManagement.SetViewModeCommand.Execute("Lists");
        Spin(400);
        _window.UpdateLayout();
        Assert.Equal("NewTaskButton", Assert.Single(Filled()).Name);

        // El tirador del panel de listas también se mueve sin puntero.
        var splitter = Assert.Single(Shown<GridSplitter>(), g => g.Name == "TaskSplitter");
        var before = InWindow(splitter).X;
        Assert.True(splitter.Focus(NavigationMethod.Tab));
        Press(Key.Right);
        _window.UpdateLayout();
        Assert.True(InWindow(splitter).X > before);
    }
}
