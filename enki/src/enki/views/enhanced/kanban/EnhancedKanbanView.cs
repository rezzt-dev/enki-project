using System;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.Converters;
using enki.Localization;
using enki.ViewModels;
using Material.Icons;
using Material.Icons.Avalonia;
using static enki.Views.EnhancedLayout;

namespace enki.Views;

/// <summary>Kanban y tareas de Polar de la mejorada. Hereda la vista completa —arrastre, menús, diálogos y
/// atajos— y recoloca las piezas: una cabecera de 48 y una fila de herramientas sin antetítulos, y añade la
/// alternativa de teclado al arrastre de tarjetas. La composición está en <c>EnhancedKanbanStyles.axaml</c>.</summary>
public sealed class EnhancedKanbanView : KanbanView
{
    /// <summary>Por debajo de este ancho de cabecera, el recuento deja su sitio al título y las acciones.</summary>
    private const double NarrowWidth = 880;

    /// <summary>Ancho de barra del tablero a partir del cual caben las etiquetas en la misma fila.</summary>
    private const double WideFiltersWidth = 1000;

    private const string MoveItemTag = "kanban-move";

    /// <summary>Tarjeta movida con el teclado: al guardar se recarga el tablero y el foco tiene que seguirla.</summary>
    private string? _followedCard;

    public EnhancedKanbanView()
    {
        var self = new Uri("avares://enki/views/enhanced/kanban/");
        Styles.Add(new StyleInclude(self) { Source = new Uri("EnhancedKanbanStyles.axaml", UriKind.Relative) });
        ComposeBoard();
        ComposeTasks();
        AddHandler(KeyDownEvent, OnMoveKey, RoutingStrategies.Tunnel);
        AddHandler(ContextRequestedEvent, OnCardMenuRequested, RoutingStrategies.Tunnel);
        // En cuanto el foco va a otra parte, se deja de seguir a la tarjeta.
        AddHandler(GotFocusEvent, (_, e) =>
        {
            if (e.Source is not Button { DataContext: KanbanCardViewModel card } || card.Card.Id != _followedCard)
                _followedCard = null;
        });
    }

    // ===================== Tablero =====================

    private void ComposeBoard()
    {
        BoardPage.Padding = default;

        var title = new Panel { VerticalAlignment = VerticalAlignment.Center };
        Move(BoardTitleText, title);
        Move(BoardSelectorButton, title);
        var selectorTitle = BoardSelectorButton.GetLogicalDescendants().OfType<TextBlock>().First();
        selectorTitle.ClearValue(TextBlock.FontSizeProperty);

        BoardSummary.Classes.Add("narrow-hides");
        foreach (var mode in BoardModes.Children.OfType<RadioButton>()) Join(mode);
        BoardModes.Spacing = 0;
        BoardModes.Margin = default;
        BoardExportButton.ClearValue(WidthProperty);
        BoardExportButton.ClearValue(HeightProperty);
        BoardExportButton.Margin = default;
        AddColumnButton.Classes.Remove("pill");
        AddColumnButton.Classes.Add("pill-primary");
        AddColumnButton.Classes.Add("header-action");
        AddColumnButton.ClearValue(HeightProperty);

        var header = Header(title, BoardSummary, BoardModes, BoardExportButton, AddColumnButton);
        BoardGrid.Children.Remove(BoardHeading);
        Grid.SetRow(header, 0);
        BoardGrid.Children.Add(header);

        // El acceso al tablero de destino tras mover una tarjeta: el único botón suelto de la rejilla.
        BoardGrid.Children.OfType<Button>().Single().Margin = new Thickness(16, 8, 16, 0);

        BoardToolbar.Margin = new Thickness(16, 8, 16, 0);
        BoardToolbar.ColumnSpacing = 8;
        ComposeBoardFilters();
        foreach (var control in BoardToolbar.GetLogicalDescendants().OfType<Control>().Where(c => c is TextBox or Button && c.Height == 34))
            control.ClearValue(HeightProperty);
        BoardToolbar.Classes.Add("kanban-toolbar");

        BoardHints.Margin = new Thickness(16, 0);
        // Cada columna deja 8 a cada lado: el borde del primer carril cae en el eje de 16.
        BoardVerticalScroll.Margin = new Thickness(8, 0, 8, 16);
        BoardHorizontalScroll.Margin = new Thickness(16, 0, 16, 16);
        // La tabla rellena 12 por dentro: con 4 fuera, el texto empieza en el eje.
        KanbanListView.Margin = new Thickness(4, 0, 4, 8);
    }

    // ===================== Gestión de tareas =====================

    private void ComposeTasks()
    {
        TasksPage.Padding = default;

        var modes = (StackPanel)TasksActions.Children[0];
        var sync = (StackPanel)TasksActions.Children[1];
        TasksActions.Children.Clear();
        foreach (var mode in modes.Children.OfType<RadioButton>()) Join(mode);

        TasksSummary.Classes.Add("narrow-hides");
        NewListButton.Classes.Add("header-action");
        NewListButton.ClearValue(HeightProperty);
        // Una sola acción rellena: en Inicio es «Nueva lista»; en Listas, «Nueva tarea», y sin listas, la
        // del estado vacío.
        BindingBase[] homeWithLists =
        [
            new Binding(nameof(PolarTaskManagementViewModel.ViewMode))
                { Converter = EnumEqualsConverter.Instance, ConverterParameter = "Home" },
            new Binding("!" + nameof(PolarTaskManagementViewModel.IsListsEmpty)),
        ];
        NewListButton.Classes.Remove("pill");
        NewListButton.BindClass("pill-primary", new MultiBinding { Converter = BoolConverters.And, Bindings = homeWithLists }, null!);
        NewListButton.BindClass("pill", new MultiBinding
        {
            Converter = new FuncMultiValueConverter<bool, bool>(values => !values.All(value => value)),
            Bindings = homeWithLists,
        }, null!);

        var header = Header(TasksTitle, TasksSummary, modes, NewListButton);
        TasksGrid.Children.Remove(TasksHeading);
        Grid.SetColumnSpan(header, 3);
        TasksGrid.Children.Add(header);

        foreach (var view in TaskViews.Children.OfType<RadioButton>()) Join(view);
        TaskViews.Margin = default;
        TaskTagFilter.Margin = default;
        TaskTagHint.Margin = default;
        // Entera: si en otro idioma ocupa tres líneas, la fila crece con ella.
        TaskTagHint.Classes.Add("tasks-tag-hint");

        var toolbar = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 16 };
        toolbar.Classes.Add("tasks-toolbar");
        Move(TaskViews, toolbar);
        var tags = new Panel { VerticalAlignment = VerticalAlignment.Center };
        Move(TaskTagFilter, tags);
        Move(TaskTagHint, tags);
        Grid.SetColumn(tags, 1);
        toolbar.Children.Add(tags);
        Grid.SetColumn(sync, 2);
        toolbar.Children.Add(sync);
        Grid.SetRow(toolbar, 1);
        Grid.SetColumnSpan(toolbar, 3);
        TasksGrid.Children.Add(toolbar);

        TaskSyncStatus.Margin = new Thickness(16, 0);
        foreach (var hint in TasksGrid.Children.OfType<Border>().Where(b => b.Classes.Contains("board-hint")))
            hint.Margin = new Thickness(16, 8, 16, 0);

        // Sin listas, la acción para empezar es la del estado vacío.
        var noLists = TasksGrid.Children.OfType<StackPanel>().Single(p => Grid.GetRow(p) == 5);
        var first = noLists.Children.OfType<Button>().Single();
        first.Classes.Remove("pill");
        first.Classes.Add("pill-primary");
        foreach (var icon in TasksGrid.GetLogicalDescendants().OfType<MaterialIcon>().Where(i => i.Width >= 24))
            icon.Width = icon.Height = 20;

        TaskSidebar.Margin = default;
        TaskSidebar.Padding = new Thickness(8, 8);
        TaskSplitterLine.Margin = default;
        TaskSplitter.Margin = default;
        TaskPane.Margin = default;
        TaskPaneHeader.Margin = new Thickness(16, 8, 16, 8);
        NewTaskButton.Classes.Remove("pill");
        NewTaskButton.Classes.Add("pill-primary");
        NewTaskButton.ClearValue(HeightProperty);
        var rows = (Control)TaskPane.Children.OfType<ScrollViewer>().Single().Content!;
        rows.Margin = new Thickness(16, 0, 16, 16);
        // Cada fila ya lleva su línea: la que abría «Completadas» la duplicaba.
        rows.GetLogicalDescendants().OfType<Rectangle>().Single().IsVisible = false;
        TaskHome.Margin = new Thickness(16, 8, 16, 0);
    }

    /// <summary>Los datos de la tarjeta pasan a otra línea cuando el carril es estrecho, en vez de cortarse.</summary>
    protected override void ArrangeCard(Button card)
    {
        if (card.DataContext is KanbanCardViewModel moved && moved.Card.Id == _followedCard)
            Dispatcher.UIThread.Post(() =>
            {
                if (moved.Card.Id != _followedCard) return;
                card.Focus(NavigationMethod.Tab);
                card.BringIntoView();
            }, DispatcherPriority.Loaded);

        var data = card.GetLogicalDescendants().OfType<Grid>().FirstOrDefault(g => g.Classes.Contains("card-data"));
        if (data is null || data.Children is [WrapPanel]) return;
        var line = new WrapPanel { LineSpacing = 4 };
        foreach (var item in data.Children.ToList()) Move(item, line);
        data.ColumnDefinitions.Clear();
        data.Children.Add(line);
    }

    /// <summary>Filtros del tablero en una sola fila. Con sitio, las etiquetas van en línea y pliegan las que
    /// no caben; sin él se abren desde un botón y el buscador cede ancho, para que la barra no pase a dos
    /// filas.</summary>
    private void ComposeBoardFilters()
    {
        var search = BoardFilters.Children.OfType<Grid>().Single();
        var quick = BoardFilters.Children.OfType<StackPanel>().Single();
        // «Limpiar» va detrás de las etiquetas: cierra todos los filtros y no empuja a ninguno.
        var clear = BoardFilters.Children.OfType<Button>().Single();
        var clearText = clear.GetLogicalDescendants().OfType<TextBlock>().Single();
        foreach (var control in new Control[] { search, quick, clear, BoardTagFilter })
            control.Margin = default;
        search.MaxWidth = double.PositiveInfinity;
        quick.Spacing = 8;

        var row = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 0, 0, 8) };
        var searchColumn = new ColumnDefinition();
        var tagsColumn = new ColumnDefinition();
        row.ColumnDefinitions = [searchColumn, new(GridLength.Auto), tagsColumn, new(GridLength.Auto)];
        var inline = new Panel { VerticalAlignment = VerticalAlignment.Top };
        var button = TagsButton();
        // Las etiquetas en línea caben en el alto de un control: sus márgenes propios hacían crecer la barra.
        inline.Classes.Add("kanban-inline-tags");
        var showAll = BoardTagFilter.GetLogicalDescendants().OfType<Button>().Single(b => b is not ToggleButton);
        showAll.Margin = new Thickness(6, 0, 0, 0);
        showAll.VerticalAlignment = VerticalAlignment.Top;
        showAll.Classes.Add("kanban-show-tags");
        Move(search, row);
        Move(quick, row);
        Move(BoardTagFilter, inline);
        row.Children.Add(inline);
        row.Children.Add(button);
        Move(clear, row);
        Grid.SetColumn(quick, 1);
        Grid.SetColumn(inline, 2);
        Grid.SetColumn(button, 2);
        Grid.SetColumn(clear, 3);
        BoardToolbar.Children.Remove(BoardFilters);
        BoardToolbar.Children.Add(row);

        bool? narrow = null;
        void Arrange(bool value)
        {
            narrow = value;
            // Las mismas columnas en los dos anchos: sustituirlas a mitad del reparto dejaba a cero las automáticas.
            searchColumn.Width = value ? GridLength.Star : GridLength.Auto;
            searchColumn.MinWidth = value ? 120 : 0;
            searchColumn.MaxWidth = value ? 260 : double.PositiveInfinity;
            tagsColumn.Width = value ? GridLength.Auto : GridLength.Star;
            search.Width = value ? double.NaN : 260;
            clearText.IsVisible = !value;
            inline.IsVisible = !value;
            button.IsVisible = value && BoardTagFilter.IsVisible;
        }
        Arrange(false);
        BoardTagFilter.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty) button.IsVisible = narrow == true && BoardTagFilter.IsVisible;
        };
        BoardToolbar.SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width < WideFiltersWidth != narrow) Arrange(e.NewSize.Width < WideFiltersWidth);
        };
    }

    private Button TagsButton()
    {
        var count = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        count[!TextBlock.TextProperty] = new Binding("TagFilter.SelectedCount");
        count[!IsVisibleProperty] = new Binding("TagFilter.SelectedCount")
        {
            Converter = new FuncValueConverter<int, bool>(n => n > 0),
        };
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        content.Children.Add(new MaterialIcon { Kind = MaterialIconKind.TagOutline, Width = 14, Height = 14 });
        content.Children.Add(count);

        var chips = new ItemsControl
        {
            ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel()),
            ItemTemplate = new FuncDataTemplate<TagFilterItemViewModel>((_, _) =>
            {
                var chip = new ToggleButton();
                chip.Classes.Add("tag-chip");
                chip[!ContentControl.ContentProperty] = new Binding("Tag");
                chip[!ToggleButton.IsCheckedProperty] = new Binding("IsSelected") { Mode = BindingMode.OneWay };
                chip[!Button.CommandProperty] = new Binding("ToggleCommand");
                return chip;
            }),
        };
        // El desplegable vive fuera del árbol de la vista: las etiquetas se toman de ella.
        chips[!ItemsControl.ItemsSourceProperty] = new Binding("DataContext.TagFilter.Items") { Source = this };

        var name = new Binding("[Kanban_Filter_Tags]") { Source = LocalizationService.Instance };
        var button = new Button
        {
            Name = "BoardTagsButton",
            Content = content,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Flyout = new Flyout
            {
                Placement = PlacementMode.BottomEdgeAlignedLeft,
                Content = new ScrollViewer { Content = chips, Width = 280, MaxHeight = 240 },
            },
        };
        button.Classes.Add("pill");
        button[!ToolTip.TipProperty] = name;
        button[!AutomationProperties.NameProperty] = name;
        return button;
    }

    /// <summary>En horizontal, «Añadir tarjeta» sale de la tira que se desplaza y queda en el extremo derecho
    /// del panel, a la vista con cualquier número de tarjetas.</summary>
    protected override void ArrangeHorizontalAdd(Button add)
    {
        if (add.Parent is not StackPanel { Parent: ScrollViewer { Parent: Grid lane } scroller }) return;
        lane.ColumnDefinitions = new ColumnDefinitions("*,Auto");
        Grid.SetColumnSpan(lane.Children[0], 2);
        add.Classes.Add("lane-add");
        add.ClearValue(HeightProperty);
        Move(add, lane);
        Grid.SetRow(add, Grid.GetRow(scroller));
        Grid.SetColumn(add, 1);
    }

    // ===================== Cabecera y piezas comunes =====================

    private static Border Header(Control title, TextBlock summary, params Control[] actions)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16 };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        Move(title, grid);
        Move(summary, right);
        summary.VerticalAlignment = VerticalAlignment.Center;
        summary.Margin = new Thickness(0, 0, 8, 0);
        foreach (var action in actions)
            Move(action, right);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);

        var header = new Border { Child = grid };
        header.Classes.Add("section-header");
        header.SizeChanged += (_, e) => header.Classes.Set("narrow", e.NewSize.Width < NarrowWidth);
        return header;
    }

    private static void Move(Control control, Panel target)
    {
        if (control.Parent is Panel) Detach(control);
        control.ClearValue(Grid.RowProperty);
        control.ClearValue(Grid.ColumnProperty);
        control.ClearValue(Grid.ColumnSpanProperty);
        target.Children.Add(control);
    }

    /// <summary>Opciones de un selector segmentado, unidas: sin el margen ni la separación que les daba la
    /// vista.</summary>
    private static void Join(RadioButton option)
    {
        option.Classes.Remove("segment-detached");
        option.ClearValue(MarginProperty);
        option.ClearValue(HeightProperty);
    }

    // ===================== Alternativa de teclado al arrastre =====================

    private void OnMoveKey(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.Control || e.Source is not Button { DataContext: KanbanCardViewModel card } button
            || !button.Classes.Contains("kanban-card") || DataContext is not KanbanViewModel vm || !CanMoveCards(vm)) return;
        var horizontal = vm.BoardOrientation == KanbanBoardOrientation.Horizontal;
        var (along, across) = e.Key switch
        {
            Key.Up => horizontal ? (0, -1) : (-1, 0),
            Key.Down => horizontal ? (0, 1) : (1, 0),
            Key.Left => horizontal ? (-1, 0) : (0, -1),
            Key.Right => horizontal ? (1, 0) : (0, 1),
            _ => (0, 0),
        };
        if (along == 0 && across == 0) return;
        e.Handled = true;
        MoveByKeyboard(vm, card, along, across);
    }

    private static bool CanMoveCards(KanbanViewModel vm) =>
        vm is { DisplayMode: KanbanDisplayMode.Board, IsListLayout: false, CardEditor: null, CardDetail: null, IsArchiveOpen: false };

    /// <summary>Mueve la tarjeta por el mismo camino que soltarla con el puntero: un puesto entre las visibles
    /// de su columna, o al final de la columna de al lado.</summary>
    private void MoveByKeyboard(KanbanViewModel vm, KanbanCardViewModel card, int along, int across)
    {
        var column = vm.Columns.FirstOrDefault(c => c.Cards.Contains(card));
        if (column is null) return;
        if (across != 0)
        {
            var index = vm.Columns.IndexOf(column) + across;
            if (index < 0 || index >= vm.Columns.Count) return;
            vm.MoveCard(card, vm.Columns[index], null);
        }
        else
        {
            var visible = column.Cards.Where(c => c.IsVisible).ToList();
            var target = visible.IndexOf(card) + along;
            if (target < 0 || target >= visible.Count) return;
            var before = along < 0 ? visible[target]
                : column.Cards.Skip(column.Cards.IndexOf(visible[target]) + 1).FirstOrDefault();
            vm.MoveCard(card, column, before);
        }
        // La lista recrea el botón, ahora y al recargar tras el guardado: ArrangeCard le devuelve el foco.
        _followedCard = card.Card.Id;
    }

    /// <summary>El menú de la tarjeta enseña las cuatro formas de moverla, con su atajo.</summary>
    private void OnCardMenuRequested(object? sender, ContextRequestedEventArgs e)
    {
        var button = (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Button>()
            .FirstOrDefault(b => b.Classes.Contains("kanban-card"));
        if (button is not { DataContext: KanbanCardViewModel card, ContextMenu: { } menu }
            || DataContext is not KanbanViewModel vm) return;

        foreach (var old in menu.Items.OfType<Control>().Where(i => Equals(i.Tag, MoveItemTag)).ToList())
            menu.Items.Remove(old);
        if (!CanMoveCards(vm)) return;

        var horizontal = vm.BoardOrientation == KanbanBoardOrientation.Horizontal;
        (string Text, Key Key, int Along, int Across)[] moves =
        [
            ("Kanban_Move_Earlier", horizontal ? Key.Left : Key.Up, -1, 0),
            ("Kanban_Move_Later", horizontal ? Key.Right : Key.Down, 1, 0),
            ("Kanban_Move_PreviousColumn", horizontal ? Key.Up : Key.Left, 0, -1),
            ("Kanban_Move_NextColumn", horizontal ? Key.Down : Key.Right, 0, 1),
        ];
        var position = 0;
        foreach (var (text, key, along, across) in moves)
        {
            var item = new MenuItem
            {
                Header = LocalizationService.Instance[text],
                InputGesture = new KeyGesture(key, KeyModifiers.Control),
                Tag = MoveItemTag,
            };
            item.Click += (_, _) => MoveByKeyboard(vm, card, along, across);
            menu.Items.Insert(position++, item);
        }
        menu.Items.Insert(position, new Separator { Tag = MoveItemTag });
    }
}
