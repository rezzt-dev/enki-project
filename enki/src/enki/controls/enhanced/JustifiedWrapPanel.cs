using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;

namespace enki.Controls;

/// <summary>Reparte sus hijos en filas y estira cada fila hasta el ancho entero. Usa las menos filas posibles y las
/// equilibra, para que no quede un control suelto ocupando solo toda la segunda. Los hijos sin ancho (ocultos o
/// que solo alojan un desplegable) no cuentan. <see cref="FixedProperty"/> deja un hijo a su ancho,
/// <see cref="StartsRowProperty"/> le hace empezar fila y <see cref="ShrinksProperty"/> le deja estrecharse (y
/// recortar su texto) antes que saltar a otra.</summary>
public sealed class JustifiedWrapPanel : Panel
{
    public static readonly StyledProperty<double> ItemSpacingProperty =
        AvaloniaProperty.Register<JustifiedWrapPanel, double>(nameof(ItemSpacing), 8);

    public static readonly StyledProperty<double> LineSpacingProperty =
        AvaloniaProperty.Register<JustifiedWrapPanel, double>(nameof(LineSpacing), 8);

    public static readonly AttachedProperty<bool> FixedProperty =
        AvaloniaProperty.RegisterAttached<JustifiedWrapPanel, Control, bool>("Fixed");

    public static readonly AttachedProperty<bool> StartsRowProperty =
        AvaloniaProperty.RegisterAttached<JustifiedWrapPanel, Control, bool>("StartsRow");

    public static readonly AttachedProperty<bool> ShrinksProperty =
        AvaloniaProperty.RegisterAttached<JustifiedWrapPanel, Control, bool>("Shrinks");

    /// <summary>Lo mínimo que queda de un hijo que se estrecha: el icono, unas letras y la flecha.</summary>
    private const double ShrunkWidth = 72;

    static JustifiedWrapPanel()
    {
        AffectsMeasure<JustifiedWrapPanel>(ItemSpacingProperty, LineSpacingProperty);
        AffectsParentMeasure<JustifiedWrapPanel>(FixedProperty, StartsRowProperty, ShrinksProperty);
    }

    public static bool GetFixed(Control child) => child.GetValue(FixedProperty);
    public static void SetFixed(Control child, bool value) => child.SetValue(FixedProperty, value);
    public static bool GetStartsRow(Control child) => child.GetValue(StartsRowProperty);
    public static void SetStartsRow(Control child, bool value) => child.SetValue(StartsRowProperty, value);
    public static bool GetShrinks(Control child) => child.GetValue(ShrinksProperty);
    public static void SetShrinks(Control child, bool value) => child.SetValue(ShrinksProperty, value);

    public double ItemSpacing
    {
        get => GetValue(ItemSpacingProperty);
        set => SetValue(ItemSpacingProperty, value);
    }

    public double LineSpacing
    {
        get => GetValue(LineSpacingProperty);
        set => SetValue(LineSpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children) child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        var rows = Rows(availableSize.Width);
        // Lo que se estrecha se mide otra vez con su hueco, para que el texto se recorte.
        foreach (var row in rows)
        foreach (var (child, narrowed) in Shrunk(row, availableSize.Width))
            child.Measure(new Size(narrowed, double.PositiveInfinity));
        var width = double.IsInfinity(availableSize.Width)
            ? rows.Select(NaturalWidth).DefaultIfEmpty().Max()
            : availableSize.Width;
        var height = rows.Sum(Tallest) + Math.Max(0, rows.Count - 1) * LineSpacing;
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var rows = Rows(finalSize.Width);
        foreach (var child in Children.Except(rows.SelectMany(row => row))) child.Arrange(default);
        var y = 0.0;
        foreach (var row in rows)
        {
            var stretched = row.Where(child => !GetFixed(child)).ToList();
            var spare = Math.Max(0, finalSize.Width - NaturalWidth(row));
            var extra = stretched.Count == 0 ? 0 : spare / stretched.Count;
            var height = Tallest(row);
            var x = 0.0;
            var shrunk = Shrunk(row, finalSize.Width).ToDictionary(pair => pair.Child, pair => pair.Width);
            for (var i = 0; i < row.Count; i++)
            {
                var width = shrunk.TryGetValue(row[i], out var narrowed) ? narrowed : row[i].DesiredSize.Width;
                // El último que se estira absorbe el resto del redondeo y la fila acaba justo en el borde.
                if (spare > 0 && row[i] == stretched.LastOrDefault())
                    width = Math.Max(0, finalSize.Width - x - row.Skip(i + 1).Sum(child => child.DesiredSize.Width + ItemSpacing));
                else if (!GetFixed(row[i]))
                    width = Math.Floor(width + extra);
                row[i].Arrange(new Rect(x, y, width, height));
                x += width + ItemSpacing;
            }
            y += height + LineSpacing;
        }
        return finalSize;
    }

    private double NaturalWidth(List<Control> row) =>
        row.Sum(child => child.DesiredSize.Width) + Math.Max(0, row.Count - 1) * ItemSpacing;

    private static double Tallest(List<Control> row) => row.Max(child => child.DesiredSize.Height);

    private List<List<Control>> Rows(double available)
    {
        var items = Children.Where(child => child.IsVisible && child.DesiredSize.Width > 0).ToList();
        var rows = Pack(items, available);
        // Con filas pedidas, el reparto es el que se ha pedido.
        if (rows.Count < 2 || Children.Any(GetStartsRow)) return rows;
        // El menor ancho que aún cabe en las mismas filas: así quedan parejas.
        var widest = items.Max(child => child.DesiredSize.Width);
        var limits = Enumerable.Range(0, items.Count)
            .SelectMany(start => Enumerable.Range(1, items.Count - start)
                .Select(count => NaturalWidth(items.GetRange(start, count))))
            .Where(limit => limit >= widest && limit < available)
            .Order();
        foreach (var limit in limits)
        {
            var balanced = Pack(items, limit);
            if (balanced.Count == rows.Count) return balanced;
        }
        return rows;
    }

    private static double PackWidth(Control child) =>
        GetShrinks(child) ? Math.Min(child.DesiredSize.Width, ShrunkWidth) : child.DesiredSize.Width;

    /// <summary>Lo que falta en una fila que no cabe se reparte entre los que se estrechan, según lo que les
    /// sobra a cada uno.</summary>
    private IEnumerable<(Control Child, double Width)> Shrunk(List<Control> row, double available)
    {
        var excess = NaturalWidth(row) - available;
        var spare = row.Where(GetShrinks).Sum(child => child.DesiredSize.Width - PackWidth(child));
        if (excess <= 0 || spare <= 0) yield break;
        var share = Math.Min(1, excess / spare);
        foreach (var child in row.Where(GetShrinks).ToList())
            yield return (child, Math.Floor(child.DesiredSize.Width - (child.DesiredSize.Width - PackWidth(child)) * share));
    }

    /// <summary>La fila pedida se mantiene aunque quien la pide esté oculto: vale para el siguiente visible.</summary>
    private bool BreaksBetween(Control previous, Control item) =>
        Children.SkipWhile(child => child != previous).Skip(1).TakeWhile(child => child != item).Append(item).Any(GetStartsRow);

    private List<List<Control>> Pack(List<Control> items, double limit)
    {
        var rows = new List<List<Control>>();
        var used = 0.0;
        foreach (var item in items)
        {
            var width = PackWidth(item);
            if (rows.Count == 0 || BreaksBetween(rows[^1][^1], item) || used + ItemSpacing + width > limit + 0.5)
            {
                rows.Add([item]);
                used = width;
            }
            else
            {
                rows[^1].Add(item);
                used += ItemSpacing + width;
            }
        }
        return rows;
    }
}
