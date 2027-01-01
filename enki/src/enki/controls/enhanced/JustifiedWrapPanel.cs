using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;

namespace enki.Controls;

/// <summary>Reparte sus hijos en filas y estira cada fila hasta el ancho entero. Usa las menos filas posibles y las
/// equilibra, para que no quede un control suelto ocupando solo toda la segunda. Los hijos sin ancho (ocultos o
/// que solo alojan un desplegable) no cuentan.</summary>
public sealed class JustifiedWrapPanel : Panel
{
    public static readonly StyledProperty<double> ItemSpacingProperty =
        AvaloniaProperty.Register<JustifiedWrapPanel, double>(nameof(ItemSpacing), 8);

    public static readonly StyledProperty<double> LineSpacingProperty =
        AvaloniaProperty.Register<JustifiedWrapPanel, double>(nameof(LineSpacing), 8);

    static JustifiedWrapPanel() => AffectsMeasure<JustifiedWrapPanel>(ItemSpacingProperty, LineSpacingProperty);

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
            var extra = Math.Max(0, finalSize.Width - NaturalWidth(row)) / row.Count;
            var height = Tallest(row);
            var x = 0.0;
            for (var i = 0; i < row.Count; i++)
            {
                var width = i == row.Count - 1 ? Math.Max(0, finalSize.Width - x) : Math.Floor(row[i].DesiredSize.Width + extra);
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
        if (rows.Count < 2) return rows;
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

    private List<List<Control>> Pack(List<Control> items, double limit)
    {
        var rows = new List<List<Control>>();
        var used = 0.0;
        foreach (var item in items)
        {
            var width = item.DesiredSize.Width;
            if (rows.Count == 0 || used + ItemSpacing + width > limit + 0.5)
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
