using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using enki.Controls;
using enki.Localization;
using Material.Icons.Avalonia;

namespace enki.Views;

/// <summary>Los diálogos de la mejorada (especificación 4.3 y 6.3): un título sin antetítulo, 420 o 640 de ancho,
/// cuerpo con desplazamiento, acciones abajo a la derecha y una sola rellena. Recompone la tarjeta de siempre sin
/// copiar comportamiento. Lo activa un estilo de <c>Enhanced.axaml</c>; la predeterminada no lo carga.</summary>
public sealed class EnhancedDialog : AvaloniaObject
{
    /// <summary>A partir de este ancho declarado, el diálogo toma el ancho grande.</summary>
    private const double WideFrom = 480;

    public static readonly AttachedProperty<bool> ComposeProperty =
        AvaloniaProperty.RegisterAttached<EnhancedDialog, ModalOverlayHost, bool>("Compose");

    /// <summary>Clave del título de la mejorada, para los diálogos sin título o cuyo título comparte clave con un
    /// botón. En la predeterminada no hace nada.</summary>
    public static readonly AttachedProperty<string?> TitleKeyProperty =
        AvaloniaProperty.RegisterAttached<EnhancedDialog, Border, string?>("TitleKey");

    static EnhancedDialog() => ComposeProperty.Changed.AddClassHandler<ModalOverlayHost>((host, _) =>
    {
        if (GetCompose(host) && host.Content is Border card && !card.Classes.Contains("dialog")) Compose(card);
    });

    public static bool GetCompose(ModalOverlayHost host) => host.GetValue(ComposeProperty);
    public static void SetCompose(ModalOverlayHost host, bool value) => host.SetValue(ComposeProperty, value);
    public static string? GetTitleKey(Border card) => card.GetValue(TitleKeyProperty);
    public static void SetTitleKey(Border card, string? value) => card.SetValue(TitleKeyProperty, value);

    internal static void Compose(Border card)
    {
        card.Classes.Add("dialog");
        if (card.Child is not { } content) return;
        var root = content is ScrollViewer { Content: Control inner } ? inner : content;

        Resize(card, root);
        Title(card, root);
        FieldLabels(card);
        Fit(card);
        Actions(card, root);
        LooseAction(root);
        if (ReferenceEquals(root, card.Child) && root is StackPanel stack) Scroll(card, stack);
    }

    private static void Resize(Border card, Control root)
    {
        // El visor de adjuntos ocupa la ventana y se mide solo: no es un diálogo de ancho fijo.
        if (card.HorizontalAlignment == HorizontalAlignment.Stretch)
        {
            card.Classes.Add("fill");
            return;
        }
        var declared = new[] { card.Width, card.MaxWidth, card.MinWidth, root.MinWidth, root.Width }
            .Where(double.IsFinite).DefaultIfEmpty().Max();
        card.Classes.Set("wide", declared > WideFrom || card.Classes.Contains("dialog-wide"));
        foreach (var property in new[] { Layoutable.WidthProperty, Layoutable.MaxWidthProperty, Layoutable.MinWidthProperty })
            card.ClearValue(property);
        card.ClearValue(Decorator.PaddingProperty);
        card.ClearValue(Layoutable.MarginProperty);
        foreach (var property in new[] { Layoutable.MinWidthProperty, Layoutable.WidthProperty, Layoutable.MaxWidthProperty, Layoutable.HeightProperty, Layoutable.MaxHeightProperty })
            root.ClearValue(property);
    }

    private static IEnumerable<Control> Parts(Control root) => root.GetLogicalDescendants().OfType<Control>()
        // Lo que vive en un desplegable no es del diálogo.
        .Where(control => control.GetLogicalAncestors().TakeWhile(a => !ReferenceEquals(a, root)).All(a => a is not Popup));

    /// <summary>El título: el marcado, o el primer rótulo. Un antetítulo de categoría sobre un título se esconde
    /// (<c>dialog-eyebrow</c>).</summary>
    private static void Title(Border card, Control root)
    {
        var texts = Parts(card).OfType<TextBlock>().ToList();
        var categories = texts.Where(text => text.Classes.Contains("dialog-eyebrow")).ToList();
        foreach (var category in categories) category.IsVisible = false;

        var titles = texts.Where(text => text.Classes.Contains("dialog-title")).ToList();
        // Marcado como título un rótulo, el nombre que iba debajo en grande queda de dato.
        foreach (var data in titles.SelectMany(Siblings).Where(text => IsHeading(text) && !titles.Contains(text)))
            Plain(data);

        var first = texts.FirstOrDefault(text => !categories.Contains(text));
        if (titles.Count == 0 && first is not null)
        {
            // Un rótulo que acompaña a un título (el nombre de la lista, la gravedad del aviso) se queda de dato.
            var next = texts.SkipWhile(text => text != first).Skip(1).FirstOrDefault();
            var found = first.Classes.Contains("eyebrow") && next is not null && IsHeading(next) ? next
                : first.Classes.Contains("eyebrow") || first.Classes.Contains("section-title") || IsHeading(first) ? first
                : texts.FirstOrDefault(IsHeading);
            if (found is not null) titles.Add(found);
        }
        // Escondida la categoría, el título de cada cara del diálogo es el encabezado que acompañaba.
        titles.AddRange(categories.SelectMany(Siblings).Where(text => IsHeading(text) && !titles.Contains(text)).ToList());

        if (GetTitleKey(card) is { } key)
        {
            if (titles.Count == 0 && root is Panel panel)
            {
                titles.Add(new TextBlock());
                panel.Children.Insert(0, titles[0]);
            }
            if (titles.Count > 0)
                titles[0].Bind(TextBlock.TextProperty, new Binding($"[{key}]") { Source = LocalizationService.Instance });
        }

        foreach (var title in titles)
        {
            Plain(title);
            title.Classes.Add("dialog-title");
            // El icono de aviso junto al título repetía lo que ya dicen la pregunta y el botón.
            if (title.Parent is StackPanel { Orientation: Orientation.Horizontal } or Grid { RowDefinitions.Count: 0 }
                && title.Parent is Panel row)
                foreach (var icon in row.Children.OfType<MaterialIcon>()) icon.IsVisible = false;
        }
    }

    private static IEnumerable<TextBlock> Siblings(TextBlock text) =>
        text.Parent is Panel panel ? panel.Children.OfType<TextBlock>().Where(other => other != text) : [];

    private static void Plain(TextBlock text)
    {
        foreach (var name in new[] { "eyebrow", "section-title", "page-title" }) text.Classes.Remove(name);
        foreach (var property in new AvaloniaProperty[]
                 {
                     TextBlock.FontSizeProperty, TextBlock.FontWeightProperty, TextBlock.ForegroundProperty,
                     TextBlock.LetterSpacingProperty, Layoutable.MarginProperty
                 })
            EnhancedLayout.Release(text, property);
    }

    private static bool IsHeading(TextBlock text) => text.IsSet(TextBlock.FontSizeProperty) && text.FontSize >= 18;

    private static void FieldLabels(Border card)
    {
        foreach (var label in Parts(card).OfType<TextBlock>().Where(text => !text.Classes.Contains("dialog-title") && text.Classes.Contains("eyebrow")).ToList())
        {
            label.Classes.Remove("eyebrow");
            label.Classes.Add("field-label");
            EnhancedLayout.Release(label, TextBlock.FontSizeProperty);
            EnhancedLayout.Release(label, TextBlock.LetterSpacingProperty);
        }
    }

    private static void Fit(Border card)
    {
        foreach (var text in Parts(card).OfType<TextBlock>())
        {
            // Los anchos puestos al texto eran los de cada tarjeta: ahora lo ciñe el diálogo.
            if (text.TextWrapping == TextWrapping.Wrap) text.ClearValue(Layoutable.MaxWidthProperty);
            EnhancedLayout.Release(text, TextBlock.LetterSpacingProperty);
            // Una frase en columna no se corta: en alemán y francés no cabe en una línea.
            if (text.Parent is StackPanel { Orientation: Orientation.Vertical }
                && text.TextWrapping == TextWrapping.NoWrap && text.TextTrimming == TextTrimming.None)
                text.TextWrapping = TextWrapping.Wrap;
        }
        // Un interruptor no toca el texto que lo explica.
        foreach (var grid in Parts(card).OfType<Grid>().Where(grid => grid.ColumnSpacing == 0 && grid.Children.OfType<ToggleSwitch>().Any()))
            grid.ColumnSpacing = 16;
    }

    private static bool IsAction(Button button) => button.Classes.Contains("modal-cancel")
        || button.Classes.Contains("dialog-dismiss") || button.Classes.Contains("pill-primary")
        || button.Classes.Contains("pill-primary-danger");

    private static void Actions(Border card, Control root)
    {
        var rows = Parts(card).OfType<Button>().Where(button => IsAction(button) && !button.Classes.Contains("icon-btn"))
            .Select(button => button.Parent).OfType<Panel>().Distinct().ToList();
        foreach (var row in rows)
        {
            var buttons = row.Children.OfType<Button>().ToList();
            // Una sola rellena: la última, que es la que confirma.
            foreach (var extra in buttons.Where(b => b.Classes.Contains("pill-primary")).SkipLast(1).ToList())
            {
                extra.Classes.Remove("pill-primary");
                extra.Classes.Add("pill");
            }
            if (ReferenceEquals(row, root))
            {
                foreach (var button in buttons) button.HorizontalAlignment = HorizontalAlignment.Right;
                continue;
            }
            row.Classes.Add("dialog-actions");
            foreach (var button in buttons) EnhancedLayout.Release(button, Layoutable.MarginProperty);
            switch (row)
            {
                case StackPanel { Orientation: Orientation.Horizontal } stack:
                    stack.Spacing = 8;
                    stack.HorizontalAlignment = HorizontalAlignment.Right;
                    break;
                case WrapPanel wrap:
                    wrap.ItemSpacing = 8;
                    wrap.LineSpacing = 8;
                    wrap.HorizontalAlignment = HorizontalAlignment.Right;
                    wrap.ItemsAlignment = WrapPanelItemsAlignment.End;
                    break;
                case Grid grid:
                    grid.ColumnSpacing = 8;
                    // Sin columnas, los botones se pisaban: van en fila.
                    if (grid.ColumnDefinitions.Count == 0) grid.HorizontalAlignment = HorizontalAlignment.Right;
                    break;
            }
        }
    }

    // «Mover a otro tablero» iba suelto sobre el título de la tarjeta: baja con las demás acciones.
    private static void LooseAction(Control root)
    {
        var actions = Parts(root).OfType<Button>().Where(button => button.Classes.Contains("modal-action")).ToList();
        var loose = actions.FirstOrDefault(button => button.Parent is StackPanel { Orientation: Orientation.Vertical });
        var group = actions.Select(button => button.Parent).OfType<StackPanel>()
            .FirstOrDefault(panel => panel.Orientation == Orientation.Horizontal);
        if (loose?.Parent is not StackPanel header || group?.Parent is not Grid footer) return;

        header.Children.Remove(loose);
        loose.Margin = default;
        var buttons = group.Children.ToList();
        group.Children.Clear();
        var wrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, VerticalAlignment = VerticalAlignment.Center };
        wrap.Children.AddRange([.. buttons, loose]);
        footer.Children.Remove(group);
        // La primera columna se queda con el sitio libre para que el grupo baje de línea si no cabe.
        footer.ColumnDefinitions = new ColumnDefinitions("*,0,Auto,Auto");
        footer.Children.Insert(0, wrap);
    }

    /// <summary>Título arriba y acciones abajo, siempre a la vista; lo de en medio se desplaza si la ventana no da
    /// para más.</summary>
    private static void Scroll(Border card, StackPanel stack)
    {
        var children = stack.Children.ToList();
        if (children.Count < 3)
        {
            stack.Spacing = 16;
            return;
        }
        var footer = children.FindLastIndex(child => child is Button button && IsAction(button)
            || child is Panel panel && panel.Classes.Contains("dialog-actions"));
        if (footer < 1) footer = children.Count;
        stack.Children.Clear();

        var body = new StackPanel { Spacing = 16 };
        body.Children.AddRange(children.Skip(1).Take(footer - 1));
        var end = new StackPanel { Spacing = 8, Margin = new Thickness(0, 16, 0, 0) };
        end.Children.AddRange(children.Skip(footer));
        var head = children[0];
        head.Margin = new Thickness(0, 0, 0, 16);
        var scroll = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        Grid.SetRow(scroll, 1);
        Grid.SetRow(end, 2);
        grid.Children.AddRange([head, scroll, end]);
        // Los atajos declarados en el cuerpo siguen valiendo.
        foreach (var binding in stack.KeyBindings.ToList()) grid.KeyBindings.Add(binding);
        card.Child = grid;
    }
}
