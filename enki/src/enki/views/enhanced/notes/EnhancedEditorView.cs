using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Rendering;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using Material.Icons.Avalonia;

namespace enki.Views;

/// <summary>El editor de la mejorada. Es el mismo editor: hereda todo su comportamiento y recoloca los mismos
/// controles, con sus órdenes, ayudas y nombres accesibles, en una barra de una fila y una fila de datos
/// alineada con la columna de lectura. No repite ni sustituye ninguna función.</summary>
public sealed class EnhancedEditorView : EditorView
{
    /// <summary>Ancho de columna que trae de fábrica Ajustes › Editor: mientras el usuario no elija otro, la
    /// mejorada lee a <c>ReadingColumnWidth</c>.</summary>
    private static readonly double FactoryColumnWidth = new AppSettings().EditorColumnWidth;

    private const double ItemSpacing = 2;

    private readonly EnhancedEditorBar _bar = new();
    private readonly EnhancedEditorMeta _meta = new();
    private readonly List<Control> _formatItems = [];
    private readonly TextBox _title;
    private readonly StackPanel _zenState = new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Right,
        Margin = new Thickness(16, 8, 16, 0),
        IsVisible = false,
    };

    private readonly Control _conflict;
    private readonly Control _saveState;
    private EditorViewModel? _watched;
    private bool _renaming;
    private int _inRow = -1;

    public EnhancedEditorView()
    {
        var root = (Grid)Content!;
        var header = EditorHeader.Children;
        var lead = (StackPanel)header[0];
        var daily = (Control)header[1];
        var linked = (Control)header[2];
        var tagsAndProperties = (Control)header[3];
        var actions = (StackPanel)header[4];
        var back = (Button)lead.Children[0];
        _title = (TextBox)lead.Children[1];
        var conflict = (Control)actions.Children[0];
        var saveState = (Control)actions.Children[1];
        var source = (Button)actions.Children[3];
        var reading = (Button)actions.Children[4];
        var encoding = (TextBlock)actions.Children[5];
        var toolbarToggle = (Button)actions.Children[6];
        var sidePanelToggle = (Button)actions.Children[7];
        var zen = (Button)actions.Children[8];
        var export = (Button)actions.Children[9];

        // La barra ocupa el sitio de la cabecera; la de formato desaparece y sus botones pasan a ella.
        root.Children.Remove(EditorHeader);
        CollectFormatItems();
        root.Children.Remove(FormattingToolbar);
        // El margen viene de un enlace a la nota: hay que retirarlo, no solo pisarlo.
        BindingOperations.GetBindingExpressionBase(root, MarginProperty)?.Dispose();
        root.Margin = default;
        root.Children.Insert(0, _bar);

        Move(back, _bar.LeadHost);
        _conflict = conflict;
        _saveState = saveState;
        var state = new[] { conflict, saveState, source, reading, toolbarToggle, sidePanelToggle, zen };
        for (var i = 0; i < state.Length; i++) Move(state[i], _bar.StateHost, i);
        foreach (var button in new[] { back, source, reading, toolbarToggle, sidePanelToggle, zen }) Square(button);
        saveState.Margin = new Thickness(8, 0);
        conflict.VerticalAlignment = VerticalAlignment.Center;

        if (export.Flyout is MenuFlyout exportMenu)
        {
            var formats = exportMenu.Items.OfType<MenuItem>().ToList();
            exportMenu.Items.Clear();
            var exportItem = MenuItemNamed("ExportItem");
            foreach (var format in formats) exportItem.Items.Add(format);
        }
        MenuItemNamed("RenameItem").Click += (_, _) => StartRename();

        Move(_title, _bar.TitleHost);
        Move(encoding, _meta.WarningHost);
        Move(daily, _meta.DailyHost);
        Move(linked, _meta.LinkedHost);
        Move(tagsAndProperties, _meta.TagsHost);
        BindingOperations.GetBindingExpressionBase(_title, TextBox.FontSizeProperty)?.Dispose();
        _title.Bind(TextBox.FontSizeProperty, _title.GetResourceObservable("FontSizeSubtitle"));
        _title.LetterSpacing = 0;
        // Un nombre largo se corta en la barra: entero, en la ayuda.
        _title.Bind(ToolTip.TipProperty, new Binding("Title"));
        TrimTitle();
        // Se queda con el hueco libre; con la barra de formato, sin comerse sus botones.
        foreach (var part in new Control[] { _bar, _bar.LeadHost, _bar.StateHost }) part.SizeChanged += (_, _) => FitTitle();
        _bar.FormatRow.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) FitTitle(); };
        _title.LostFocus += (_, _) =>
        {
            _renaming = false;
            Dispatcher.UIThread.Post(UpdateTitle);
        };
        encoding.VerticalAlignment = VerticalAlignment.Center;
        TagsBox.Classes.Remove("card");
        TagsBox.Padding = default;
        LinkedCardsTrigger.Height = 28;
        Square(PropertiesTrigger);
        if (daily is Panel days)
        {
            foreach (var button in days.Children.OfType<Button>()) Square(button);
            foreach (var date in days.Children.OfType<Border>()) date.Classes.Remove("card");
        }

        // La hoja sin marco: la fila de datos va dentro de la columna del editor, así el panel lateral no
        // la descentra.
        EditorBorder.Classes.Remove("card");
        EditorBorder.Padding = default;
        // La zona donde se escribe, con el color de los campos: a lo ancho y con la fila de datos incluida.
        EditorBorder.Bind(Border.BackgroundProperty, EditorBorder.GetResourceObservable("InputBackgroundBrush"));
        // En modo fuente los enlaces salían en el azul del control, ilegible en oscuro: van con el color del
        // texto y subrayados, como en lectura.
        var textView = Editor.TextArea.TextView;
        textView.Bind(TextView.LinkTextForegroundBrushProperty, textView.GetResourceObservable("TextPrimaryBrush"));
        var body = (Grid)EditorBorder.Child!;
        body.RowDefinitions.Insert(1, new RowDefinition(GridLength.Auto));
        Grid.SetRow(CodeBlockInputHost, 2);
        Grid.SetRow(_meta, 1);
        body.Children.Add(_meta);
        // En modo zen no hay barra: el estado de guardado y el conflicto bajan a la fila de datos.
        Grid.SetRow(_zenState, 1);
        body.Children.Add(_zenState);
        EditorColumnHost.Margin = default;
        // Arriba, la mitad: el resto lo deja la fila de datos sobre el nombre, y el texto empieza donde antes. Sin
        // esa fila, en modo zen, vuelve a ser entero.
        var metaRow = (Control)_meta.Content!;
        void PadText() => Editor.Padding = new Thickness(24, metaRow.IsVisible ? 8 : 16, 24, 16);
        metaRow.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) PadText(); };
        PadText();

        SidePanel.Classes.Remove("card");
        SidePanel.Width = 360;
        // El panel va sobre el lienzo, sin caja: secciones separadas por una línea.
        BindingOperations.GetBindingExpressionBase(SidePanel, Border.BackgroundProperty)?.Dispose();
        SidePanel.Bind(Border.BackgroundProperty, SidePanel.GetResourceObservable("AppBackgroundBrush"));
        // ApplyHeaderDensity decide si el estado de guardado lleva texto, también en la vista simplificada.
        BindingOperations.GetBindingExpressionBase(SaveStatusLabel, IsVisibleProperty)?.Dispose();
        ((Border)SidePanelHost.Children[0]).Margin = default;
        ArrangeConflictActions();
        new EnhancedEditorSections().Adopt(SidePanel);

        _bar.FormatViewport.SizeChanged += (_, _) => FitFormatRow();
        foreach (var item in _formatItems) item.PropertyChanged += OnFormatItemChanged;
        _bar.OverflowPanel.AddHandler(Button.ClickEvent, OnOverflowClick);
        _bar.OverflowPanel.KeyDown += OnOverflowKeyDown;
        _bar.OverflowButton.Click += (_, _) => _bar.OverflowPopup.IsOpen = !_bar.OverflowPopup.IsOpen;
        // Al abrirse, el foco entra en él: con teclado no habría forma de llegar.
        _bar.OverflowPopup.Opened += (_, _) => Dispatcher.UIThread.Post(
            () => _bar.OverflowPanel.Children.FirstOrDefault(item => item.IsVisible && item.Focusable)
                ?.Focus(NavigationMethod.Tab), DispatcherPriority.Background);

        Editor.TextChanged += (_, _) => UpdateTitle();
        DataContextChanged += (_, _) => Watch(DataContext as EditorViewModel);
        AttachedToVisualTree += (_, _) => Watch(DataContext as EditorViewModel);
        DetachedFromVisualTree += (_, _) => Watch(null);
    }

    // ===================== Ganchos del editor =====================

    protected override double ReadingColumnWidth => EditorPreferences.ColumnWidth == FactoryColumnWidth
        ? Application.Current!.TryFindResource("ReadingColumnWidth", out var width) && width is double value
            ? value : EditorPreferences.ColumnWidth
        : EditorPreferences.ColumnWidth;

    protected override void ApplyHeaderDensity(EditorViewModel vm, bool compact)
    {
        // Hay una fila propia para las etiquetas, así que no se esconden al estrechar; el estado de guardado
        // se explica con texto mientras la barra lo permita, y en la simplificada, que no lleva formato, siempre.
        TagsBox.IsVisible = vm.ShowFullViewChrome;
        SaveStatusLabel.IsVisible = !vm.ShowFullViewChrome || Bounds.Width >= 640;
    }

    protected override void OnColumnLayoutApplied()
    {
        _meta.Width = EditorColumnHost.Width;
        _meta.HorizontalAlignment = EditorColumnHost.HorizontalAlignment;
    }

    // ===================== Barra de formato en una fila =====================

    // Cada grupo de la barra predeterminada es su botón de plegar más un panel con sus acciones. Aquí van
    // seguidos, y el botón de plegar hace además de separador entre grupos.
    private void CollectFormatItems()
    {
        foreach (var group in FormattingToolbar.Children.OfType<StackPanel>().ToList())
        {
            var toggle = (Button)group.Children[0];
            var actions = (StackPanel)group.Children[1];
            var expanded = $"IsToolbar{toggle.CommandParameter}Expanded";
            // 24 es el mínimo pulsable.
            toggle.Width = 24;
            toggle.Height = 28;
            foreach (var arrow in ((Panel)toggle.Content!).Children.OfType<MaterialIcon>()) arrow.Width = arrow.Height = 14;
            _formatItems.Add(toggle);
            group.Children.Remove(toggle);
            foreach (var action in actions.Children.ToList())
            {
                actions.Children.Remove(action);
                if (action is Button button) Square(button);
                else if (action is Panel holder)
                {
                    // Imagen y tablas: el botón con su desplegable.
                    holder.Width = 28;
                    foreach (var opener in holder.Children.OfType<Button>()) Square(opener);
                }
                action.Bind(IsVisibleProperty, new Binding(expanded));
                _formatItems.Add(action);
            }
        }
    }

    private void OnFormatItemChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != IsVisibleProperty) return;
        _inRow = -1;
        Dispatcher.UIThread.Post(FitFormatRow);
    }

    /// <summary>Deja en la fila los botones que caben, en su orden, y el resto en «⋯».</summary>
    private void FitFormatRow()
    {
        var available = _bar.FormatViewport.Bounds.Width;
        if (available <= 0) return;

        var total = _formatItems.Where(item => item.IsVisible).Sum(item => item.Width + ItemSpacing);
        var fit = _formatItems.Count;
        if (total > available)
        {
            var room = available - (_bar.OverflowButton.Width is var w && double.IsNaN(w) ? 28 : w) - ItemSpacing;
            var used = 0d;
            for (fit = 0; fit < _formatItems.Count; fit++)
            {
                var item = _formatItems[fit];
                if (!item.IsVisible) continue;
                used += item.Width + ItemSpacing;
                if (used > room) break;
            }
            // Un botón de plegar no se queda al final de la fila sin su grupo.
            if (fit > 0 && _formatItems[fit - 1].Classes.Contains("toolbar-group-toggle")) fit--;
        }
        if (fit == _inRow) return;
        _inRow = fit;

        _bar.FormatRow.Children.RemoveAll(_formatItems);
        _bar.OverflowPanel.Children.Clear();
        _bar.FormatRow.Children.InsertRange(0, _formatItems.Take(fit));
        _bar.OverflowPanel.Children.AddRange(_formatItems.Skip(fit));
        _bar.OverflowButton.IsVisible = fit < _formatItems.Count;
        if (!_bar.OverflowButton.IsVisible) _bar.OverflowPopup.IsOpen = false;
    }

    // Una acción cierra «⋯»; las que abren su propio desplegable y las de plegar un grupo lo dejan abierto.
    private void OnOverflowClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button button || button.Classes.Contains("toolbar-group-toggle")) return;
        if (button == TextToolsButton || button == ImageToolsButton || button == TableToolsButton) return;
        if (!_bar.OverflowPanel.Children.Any(item => item == button)) return;
        _bar.OverflowPopup.IsOpen = false;
    }

    private void OnOverflowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.Handled) return;
        _bar.OverflowPopup.IsOpen = false;
        _bar.OverflowButton.Focus(NavigationMethod.Tab);
        e.Handled = true;
    }

    // ===================== Estado y conflicto =====================

    private void PlaceState()
    {
        var zen = _watched?.IsZenMode == true;
        var host = zen ? _zenState : _bar.StateHost;
        _zenState.IsVisible = zen;
        if (_saveState.Parent == host) return;
        Move(_conflict, host, 0);
        Move(_saveState, host, 1);
    }

    // Las cuatro salidas del conflicto, seguidas y en varias líneas si no caben: en la predeterminada dos se
    // pintan una encima de la otra.
    private void ArrangeConflictActions()
    {
        var buttons = ExternalConflictActions.Children.ToArray();
        ExternalConflictActions.Children.Clear();
        ExternalConflictActions.ColumnDefinitions.Clear();
        var row = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right, ItemsAlignment = WrapPanelItemsAlignment.End,
            ItemSpacing = 8, LineSpacing = 8
        };
        var (diff, load, keep, copy) = (buttons[0], buttons[1], buttons[2], buttons[3]);
        load.Margin = default;
        row.Children.AddRange([diff, copy, load, keep]);
        ExternalConflictActions.Children.Add(row);
    }

    // ===================== Título =====================

    // Una caja de texto corta sin puntos suspensivos: mientras no se edita, el nombre se pinta encima.
    private void TrimTitle()
    {
        var caption = new TextBlock { IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis };
        caption.Classes.Add("title-caption");
        caption.Bind(TextBlock.TextProperty, _title.GetObservable(TextBox.TextProperty));
        caption.Bind(TextBlock.FontSizeProperty, _title.GetObservable(TextBox.FontSizeProperty));
        caption.Bind(TextBlock.FontWeightProperty, _title.GetObservable(TextBox.FontWeightProperty));
        void Sync()
        {
            var editing = _title.IsKeyboardFocusWithin;
            caption.IsVisible = _title.IsVisible && !editing;
            _title.Opacity = caption.IsVisible ? 0 : 1;
        }
        _title.GotFocus += (_, _) => Sync();
        _title.LostFocus += (_, _) => Dispatcher.UIThread.Post(Sync);
        _title.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) Sync(); };
        _bar.TitleHost.Children.Add(caption);
        Sync();
    }

    private void FitTitle()
    {
        // 16 es el relleno de la barra.
        var free = _bar.Bounds.Width - _bar.LeadHost.Bounds.Width - _bar.StateHost.Bounds.Width - 16;
        _bar.TitleHost.MaxWidth = Math.Max(96, free * (_bar.FormatRow.IsVisible ? 0.4 : 1));
    }

    private void Watch(EditorViewModel? vm)
    {
        if (_watched is not null) _watched.PropertyChanged -= OnWatchedChanged;
        _watched = vm;
        _renaming = false;
        if (vm is not null) vm.PropertyChanged += OnWatchedChanged;
        UpdateTitle();
        PlaceState();
    }

    private void OnWatchedChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(EditorViewModel.Title)) UpdateTitle();
        else if (e.PropertyName is nameof(EditorViewModel.IsZenMode)) PlaceState();
    }

    /// <summary>El título no se repite cuando el primer encabezado de la nota ya lo dice; «Renombrar» lo
    /// vuelve a enseñar.</summary>
    private void UpdateTitle() => _title.IsVisible = _renaming || _title.IsKeyboardFocusWithin
        || _watched is not { } vm
        || !string.Equals(FirstHeading(), vm.Title.Trim(), StringComparison.OrdinalIgnoreCase);

    private string? FirstHeading()
    {
        foreach (var line in Editor.Document.Lines)
        {
            var text = Editor.Document.GetText(line).Trim();
            if (text.Length == 0) continue;
            return text.StartsWith("# ", StringComparison.Ordinal) ? text[2..].TrimEnd('#').Trim() : null;
        }
        return null;
    }

    private void StartRename()
    {
        _renaming = true;
        UpdateTitle();
        Dispatcher.UIThread.Post(() => _title.Focus(), DispatcherPriority.Background);
    }

    // ===================== Traslado =====================

    private MenuItem MenuItemNamed(string name) =>
        ((MenuFlyout)_bar.MoreButton.Flyout!).Items.OfType<MenuItem>().Single(item => item.Name == name);

    private static void Move(Control control, Panel host, int? index = null)
    {
        ((Panel)control.Parent!).Children.Remove(control);
        host.Children.Insert(index ?? host.Children.Count, control);
    }

    private static void Square(Button button)
    {
        button.Width = 28;
        button.Height = 28;
    }
}
