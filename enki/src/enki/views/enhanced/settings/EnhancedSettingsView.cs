using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using enki.Controls;
using enki.ViewModels;
using Material.Icons;
using Material.Icons.Avalonia;
using static enki.Views.EnhancedLayout;

namespace enki.Views;

/// <summary>Ajustes de la mejorada. Hereda la vista completa —búsqueda, arrastre, captura de atajos y
/// diálogos— y recoloca sus controles: navegación estrecha, contenido centrado en 640, cada opción como una
/// fila (nombre a la izquierda, control a la derecha, o debajo si no caben) y «Restablecer» al final. La
/// composición visual está en <c>EnhancedSettingsStyles.axaml</c>.</summary>
public sealed class EnhancedSettingsView : SettingsView
{
    private const double NavWidth = 240;
    private const double ColumnWidth = 640;

    /// <summary>Por debajo de este ancho de columna, los controles que no son interruptores bajan.</summary>
    private const double SideBySideWidth = 560;

    private const double SelectorWidth = 240;

    /// <summary>La escala de espaciado de la mejorada.</summary>
    private static readonly double[] Scale = [0, 2, 4, 8, 12, 16, 24, 32, 48];

    private sealed record Row(Control Control, Thickness Margin, HorizontalAlignment Alignment);

    private readonly List<Row> _rows = [];
    private bool _stacked;

    public EnhancedSettingsView()
    {
        var self = new Uri("avares://enki/views/enhanced/settings/");
        Styles.Add(new StyleInclude(self) { Source = new Uri("EnhancedSettingsStyles.axaml", UriKind.Relative) });

        var lead = ComposeFrame();
        var controls = SettingsContent.GetLogicalDescendants().OfType<Control>().Where(c => c != lead).ToList();
        SnapSpacing(controls);
        ComposeCards(controls);
        ComposeHeadings(controls);
        JoinSegments(controls);
        ComposeToggleRows(controls);
        ComposeControlRows(controls);
        ComposeShortcuts();
        MoveResetButtons();
        Replace(DashboardPreviewFrame, new EnhancedDashboardMiniature());
        ComposeGridEditor(controls.OfType<DashboardGridEditor>().Single());
        // El editor de temas se crea al editar uno: aquí, con sus acciones bajo el nombre.
        DataTemplates.Add(new FuncDataTemplate<ThemeEditorViewModel>((_, _) => CreateThemeEditor()));

        SettingsContent.SizeChanged += (_, e) => Stack(e.NewSize.Width < SideBySideWidth);

        // La vista enlaza un objeto a un booleano y el diálogo no llegaba a abrirse.
        this.FindControl<ModalOverlayHost>("ExternalCalendarRemovalDialog")!.Bind(ModalOverlayHost.IsOpenProperty,
            new Binding(nameof(SettingsViewModel.PendingExternalCalendarRemoval)) { Converter = ObjectConverters.IsNotNull });
        FitWidgetPreview();
    }

    // El widget se previsualiza al ancho del contenido; en el diálogo de 640 se reduce en vez de cortarse.
    private void FitWidgetPreview()
    {
        var preview = this.GetLogicalDescendants().OfType<DashboardWidgetPreviewHost>().Single();
        var stage = (Panel)preview.Parent!;
        var index = stage.Children.IndexOf(preview);
        stage.Children.RemoveAt(index);
        stage.Children.Insert(index, new Viewbox
        {
            StretchDirection = Avalonia.Media.StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = preview
        });
    }

    // ===================== Marco: navegación y cabecera =====================

    private TextBlock ComposeFrame()
    {
        SettingsRoot.ColumnDefinitions = new ColumnDefinitions { new(NavWidth, GridUnitType.Pixel), new(1, GridUnitType.Star) };
        SettingsNav.Margin = default;
        SettingsNav.RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto");

        var eyebrow = (TextBlock)SettingsNavHeader.Children[0];
        var navTitle = (TextBlock)SettingsNavHeader.Children[1];
        eyebrow.IsVisible = false;
        navTitle.ClearValue(TextBlock.FontSizeProperty);
        SettingsNavHeader.Spacing = 0;
        SettingsNavHeader.Margin = default;
        SettingsNavHeader.VerticalAlignment = VerticalAlignment.Center;
        Detach(SettingsNavHeader);
        SettingsNav.Children.Insert(0, new Border { Classes = { "settings-nav-header" }, Child = SettingsNavHeader });
        ((Grid)SettingsSearchBox.Parent!).Margin = new Thickness(8);
        SettingsNav.Children.OfType<ScrollViewer>().Single().Margin = new Thickness(8, 0);

        var header = (StackPanel)SettingsHeader.Child!;
        var title = (TextBlock)header.Children[0];
        var description = (TextBlock)header.Children[1];
        var autoSave = (TextBlock)header.Children[2];
        header.Children.Remove(description);
        header.Children.Remove(autoSave);

        // La explicación se desplaza con el contenido y el aviso de guardado va al pie de la navegación: la
        // cabecera fija se queda en una línea.
        autoSave.Margin = new Thickness(16, 8);
        autoSave.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        Grid.SetRow(autoSave, 3);
        SettingsNav.Children.Add(autoSave);

        SettingsHeader.ClearValue(Decorator.PaddingProperty);
        SettingsHeader.ClearValue(Border.PaddingProperty);
        SettingsHeader.Classes.Add("section-header");
        title.ClearValue(TextBlock.FontSizeProperty);
        header.Spacing = 0;
        header.MaxWidth = ColumnWidth;
        header.VerticalAlignment = VerticalAlignment.Center;

        SettingsContent.Margin = new Thickness(24, 0, 24, 32);
        SettingsContent.Spacing = 0;
        SettingsContent.MaxWidth = ColumnWidth;
        description.Margin = new Thickness(0, 16);
        SettingsContent.Children.Insert(0, description);
        return description;
    }

    // ===================== Secciones =====================

    private static void SnapSpacing(IEnumerable<Control> controls)
    {
        foreach (var control in controls)
        {
            if (control.IsSet(MarginProperty))
            {
                var margin = control.Margin;
                control.Margin = new Thickness(Snap(margin.Left), Snap(margin.Top), Snap(margin.Right), Snap(margin.Bottom));
            }
            if (control is StackPanel stack) stack.Spacing = Snap(stack.Spacing);
        }
    }

    private static double Snap(double value) =>
        Math.CopySign(Scale.OrderBy(step => Math.Abs(step - Math.Abs(value))).ThenByDescending(step => step).First(), value);

    private static bool IsSection(Control control) => control is Border border && border.Classes.Contains("settings-section");

    private void ComposeCards(IReadOnlyList<Control> controls)
    {
        // Entre secciones manda la línea de cada una: sus contenedores no añaden aire.
        foreach (var stack in controls.OfType<StackPanel>())
            if (stack.GetLogicalDescendants().OfType<Control>().Any(IsSection)) stack.Spacing = 0;

        OnCanvas(DangerZoneCard);
        DangerZoneCard.Classes.Add("danger");

        CommunitySkillsLink.ClearValue(Avalonia.Controls.Primitives.TemplatedControl.PaddingProperty);
        CommunitySkillsLink.Classes.Add("settings-link");
        AboutInitial.ClearValue(TextBlock.FontSizeProperty);
        AboutInitial.Classes.Add("about-initial");
        AboutName.ClearValue(TextBlock.FontSizeProperty);
        AboutName.Classes.Add("about-name");

        var previewHeader = ((StackPanel)DashboardPreviewFrame.Parent!).Children[0];
        previewHeader.Margin = new Thickness(0, 0, 0, 16);
        ((StackPanel)previewHeader.Parent!).Spacing = 0;
    }

    private void ComposeHeadings(IEnumerable<Control> controls)
    {
        // El nombre de cada apartado mientras se busca.
        foreach (var section in controls.OfType<SettingsSearchOption>().Where(o => o.Section is not null))
            if (section.Child is Panel panel)
                foreach (var heading in panel.Children.OfType<TextBlock>().Where(t => t.Classes.Contains("section-title")))
                    heading.Classes.Add("settings-heading");

        // Sin iconos de adorno junto a los títulos; los que avisan de un problema se quedan.
        foreach (var title in controls.OfType<TextBlock>().Where(t => t.Classes.Contains("section-title")))
        {
            if (title.Parent is not Panel header) continue;
            foreach (var icon in header.Children.OfType<MaterialIcon>()
                         .Where(i => i.Kind is not (MaterialIconKind.AlertCircleOutline or MaterialIconKind.AlertOutline)))
            {
                icon.IsVisible = false;
                if (header is Grid grid) grid.ColumnSpacing = 0;
                else if (header is StackPanel stack) stack.Spacing = 0;
            }
        }

        // En las listas explicativas el icono acompaña a la primera línea.
        foreach (var grid in controls.OfType<Grid>().Where(g => g.RowDefinitions.Count > 1 && g.Classes.Contains("icon-text-row")))
            foreach (var icon in grid.Children.OfType<MaterialIcon>())
            {
                IconTextAlignment.SetIsEnabled(icon, false);
                icon.VerticalAlignment = VerticalAlignment.Top;
                icon.Margin = new Thickness(0, 2, 12, 0);
            }

        // Títulos que repiten el de la página o el de su única fila.
        VaultSizeTitle.IsVisible = false;
        ConfirmDeleteTitle.IsVisible = false;
        BackupsTitle.IsVisible = false;
        ShortcutsTitle.IsVisible = false;
    }

    // ===================== Filas =====================

    private static bool IsSelector(Control control) =>
        control is Panel { Children.Count: >= 2 and <= 4 } panel
        && panel.Children.All(c => c is RadioButton radio && radio.Classes.Contains("segment")
                                   && !radio.Classes.Contains("segment-detached"));

    /// <summary>Las opciones de un selector se tocan y comparten borde.</summary>
    private static void JoinSegments(IEnumerable<Control> controls)
    {
        foreach (var panel in controls.OfType<Panel>().Where(IsSelector))
        {
            if (panel is StackPanel stack) stack.Spacing = 0;
            foreach (var option in panel.Children) option.ClearValue(MarginProperty);
        }
    }

    /// <summary>El nombre pasa dentro del interruptor: toda la fila se pulsa.</summary>
    private static void ComposeToggleRows(IEnumerable<Control> controls)
    {
        foreach (var toggle in controls.OfType<ToggleSwitch>())
        {
            if (toggle.Parent is not Grid { ColumnDefinitions.Count: 2, Children.Count: 2 } row
                || Grid.GetColumn(toggle) != 1) continue;
            var label = row.Children.Single(c => c != toggle);
            row.Children.Remove(label);
            label.Margin = default;
            Grid.SetColumn(toggle, 0);
            Grid.SetColumnSpan(toggle, 2);
            toggle.Content = label;
            toggle.Classes.Add("row");
        }
    }

    private void ComposeControlRows(IReadOnlyList<Control> controls)
    {
        foreach (var grid in controls.OfType<Grid>())
        {
            if (grid.Children.Count != 2) continue;
            var columns = grid.ColumnDefinitions;
            // «Nombre | control».
            if (columns.Count == 2 && columns[0].Width.IsStar && columns[1].Width.IsAuto
                && grid.RowDefinitions.Count <= 1
                && grid.Children.SingleOrDefault(c => Grid.GetColumn(c) == 1) is { } control
                && control is StackPanel or NumericUpDown or Button or ComboBox)
            {
                grid.RowDefinitions = new RowDefinitions("Auto,Auto");
                Track(control);
            }
            // Nombre encima y campo debajo: el campo sube a la derecha.
            else if (columns.Count <= 1 && grid.RowDefinitions.Count == 2
                     && grid.Children.SingleOrDefault(c => Grid.GetRow(c) == 1) is { } field
                     && field is NumericUpDown or ComboBox)
            {
                grid.ColumnDefinitions = new ColumnDefinitions("*,Auto");
                grid.ColumnSpacing = 16;
                Place(field, false, field.Margin, HorizontalAlignment.Right);
                Track(field);
            }
        }

        // Un selector bajo su nombre: el nombre y la explicación a la izquierda, el selector a la derecha.
        foreach (var stack in controls.OfType<StackPanel>().Where(s => s.Orientation == Orientation.Vertical))
        {
            for (var index = 1; index < stack.Children.Count; index++)
            {
                var selector = stack.Children[index];
                if (selector is not ComboBox && !IsSelector(selector)) continue;
                var text = stack.Children[index - 1];
                if (!IsCaption(text)) continue;

                var row = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    RowDefinitions = new RowDefinitions("Auto,Auto"),
                    ColumnSpacing = 16
                };
                stack.Children.RemoveAt(index);
                stack.Children.RemoveAt(index - 1);
                text.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(text);
                row.Children.Add(selector);
                stack.Children.Insert(index - 1, row);
                Place(selector, false, default, HorizontalAlignment.Right);
                Track(selector);
            }
        }
    }

    /// <summary>Un nombre, una explicación o los dos juntos.</summary>
    private static bool IsCaption(Control control) =>
        control is TextBlock
        || control is StackPanel { Orientation: Orientation.Vertical, Children.Count: > 0 } panel
        && panel.Children.All(c => c is TextBlock);

    private void Track(Control control)
    {
        if (control is ComboBox combo) combo.Width = SelectorWidth;
        var alignment = control is ComboBox or NumericUpDown ? HorizontalAlignment.Right : control.HorizontalAlignment;
        control.VerticalAlignment = VerticalAlignment.Center;
        _rows.Add(new Row(control, control.Margin, alignment));
        Place(control, _stacked, control.Margin, alignment);
    }

    private static void Place(Control control, bool stacked, Thickness margin, HorizontalAlignment alignment)
    {
        Grid.SetRow(control, stacked ? 1 : 0);
        Grid.SetColumn(control, stacked ? 0 : 1);
        control.Margin = stacked ? new Thickness(0, 8, 0, 0) : margin;
        control.HorizontalAlignment = stacked ? HorizontalAlignment.Left : alignment;
    }

    private void Stack(bool stacked)
    {
        if (stacked == _stacked) return;
        _stacked = stacked;
        foreach (var row in _rows) Place(row.Control, stacked, row.Margin, row.Alignment);
    }

    // ===================== Editores =====================

    /// <summary>Dos fichas de color por fila en la ventana mínima y tres en la columna completa.</summary>
    private const double ThemeSlotWidth = 210;

    private static ThemeEditorView CreateThemeEditor()
    {
        var editor = new ThemeEditorView();
        var header = (Grid)((Grid)editor.Content!).Children[0];
        header.Margin = new Thickness(0, 0, 0, 16);
        header.RowDefinitions = new RowDefinitions("Auto,Auto");
        header.RowSpacing = 8;
        Grid.SetColumnSpan(header.Children[0], 2);
        GoBelow(header.Children[1], 2);
        editor.Styles.Add(new Style(x => x.OfType<WrapPanel>().Class("theme-slots"))
        {
            Setters = { new Setter(WrapPanel.ItemWidthProperty, ThemeSlotWidth) }
        });
        // La muestra repite la del selector de color: sin ella, el código cabe entero.
        editor.Styles.Add(new Style(x => x.OfType<Border>().Class("theme-swatch"))
        {
            Setters = { new Setter(Visual.IsVisibleProperty, false) }
        });
        return editor;
    }

    /// <summary>«Organizar» pasa bajo las columnas y las filas: en la ventana mínima no cabía al lado.</summary>
    private static void ComposeGridEditor(DashboardGridEditor editor)
    {
        var button = editor.FindControl<Button>("AutoArrangeButton")!;
        var bar = (Grid)button.Parent!;
        bar.RowDefinitions = new RowDefinitions("Auto,Auto");
        bar.RowSpacing = 8;
        GoBelow(button, bar.ColumnDefinitions.Count);
    }

    private static void GoBelow(Control control, int columns)
    {
        Grid.SetRow(control, 1);
        Grid.SetColumn(control, 0);
        Grid.SetColumnSpan(control, columns);
        control.HorizontalAlignment = HorizontalAlignment.Left;
    }

    // ===================== Atajos y «Restablecer» =====================

    private void ComposeShortcuts() =>
        ShortcutCategoryList.ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel());

    private void MoveResetButtons()
    {
        MoveToEnd(ResetShortcutsButton, SettingsSection.Shortcuts, "Settings_Nav_Shortcuts Settings_Shortcuts_ResetAllButton");
        MoveToEnd(ResetDashboardButton, SettingsSection.Dashboard, "Settings_Nav_Dashboard Settings_Dashboard_Reset");
    }

    private void MoveToEnd(Button button, SettingsSection section, string searchKeys)
    {
        var page = (Panel)SettingsContent.GetLogicalDescendants().OfType<SettingsSearchOption>()
            .Single(o => o.Section == section).Child!;
        Detach(button);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Margin = default;
        page.Children.Add(new SettingsSearchOption
        {
            ResourceKeys = searchKeys,
            Child = new Border { Classes = { "card", "settings-section" }, Child = button }
        });
    }
}
