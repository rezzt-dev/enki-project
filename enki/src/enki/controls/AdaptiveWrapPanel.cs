using System;
using Avalonia;
using Avalonia.Controls;

namespace enki.Controls;

/// <summary>Rejilla que reparte el ancho disponible en tantas columnas iguales como quepan.
///
/// Es el panel de las fichas del catálogo de widgets de Ajustes › Inicio. Un <c>WrapPanel</c> con
/// <c>ItemWidth</c> fijo deja un hueco vacío a la derecha y, si el contenido de la ficha pide más ancho
/// que el fijado, lo pinta fuera del borde. Aquí cada columna mide al menos <see cref="MinItemWidth"/> y
/// las columnas se estiran hasta ocupar toda la fila, así que las fichas siempre llenan el ancho y nunca
/// bajan del mínimo con el que su contenido cabe entero.
///
/// Las filas toman el alto del hijo más alto de cada una, para que las fichas de una fila queden
/// alineadas.</summary>
public sealed class AdaptiveWrapPanel : Panel
{
    public static readonly StyledProperty<double> MinItemWidthProperty =
        AvaloniaProperty.Register<AdaptiveWrapPanel, double>(nameof(MinItemWidth), 280);

    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<AdaptiveWrapPanel, int>(nameof(MaxColumns), 4);

    public static readonly StyledProperty<double> ColumnSpacingProperty =
        AvaloniaProperty.Register<AdaptiveWrapPanel, double>(nameof(ColumnSpacing));

    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<AdaptiveWrapPanel, double>(nameof(RowSpacing));

    static AdaptiveWrapPanel()
    {
        AffectsMeasure<AdaptiveWrapPanel>(MinItemWidthProperty, MaxColumnsProperty, ColumnSpacingProperty, RowSpacingProperty);
    }

    public double MinItemWidth
    {
        get => GetValue(MinItemWidthProperty);
        set => SetValue(MinItemWidthProperty, value);
    }

    public int MaxColumns
    {
        get => GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    public double ColumnSpacing
    {
        get => GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    public double RowSpacing
    {
        get => GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    private int ColumnsFor(double width)
    {
        var maxColumns = Math.Max(1, MaxColumns);
        if (double.IsInfinity(width) || double.IsNaN(width))
            return maxColumns;

        var minWidth = Math.Max(1, MinItemWidth);
        var columns = (int)Math.Floor((width + ColumnSpacing) / (minWidth + ColumnSpacing));
        return Math.Clamp(columns, 1, maxColumns);
    }

    private double ItemWidthFor(double width, int columns)
    {
        if (double.IsInfinity(width) || double.IsNaN(width))
            return MinItemWidth;

        return Math.Max(0, (width - ColumnSpacing * (columns - 1)) / columns);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var columns = ColumnsFor(availableSize.Width);
        var itemWidth = ItemWidthFor(availableSize.Width, columns);

        double totalHeight = 0, rowHeight = 0;
        var visibleIndex = 0;
        var usedColumns = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible)
                continue;

            child.Measure(new Size(itemWidth, double.PositiveInfinity));
            var column = visibleIndex % columns;
            if (column == 0 && visibleIndex > 0)
            {
                totalHeight += rowHeight + RowSpacing;
                rowHeight = 0;
            }

            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            usedColumns = Math.Max(usedColumns, column + 1);
            visibleIndex++;
        }

        totalHeight += rowHeight;
        var desiredWidth = double.IsInfinity(availableSize.Width)
            ? usedColumns * itemWidth + Math.Max(0, usedColumns - 1) * ColumnSpacing
            : availableSize.Width;
        return new Size(desiredWidth, totalHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = ColumnsFor(finalSize.Width);
        var itemWidth = ItemWidthFor(finalSize.Width, columns);

        var visible = new System.Collections.Generic.List<Control>();
        foreach (var child in Children)
        {
            if (child.IsVisible)
                visible.Add(child);
        }

        double y = 0;
        for (var start = 0; start < visible.Count; start += columns)
        {
            var end = Math.Min(start + columns, visible.Count);
            double rowHeight = 0;
            for (var i = start; i < end; i++)
                rowHeight = Math.Max(rowHeight, visible[i].DesiredSize.Height);

            for (var i = start; i < end; i++)
            {
                var x = (i - start) * (itemWidth + ColumnSpacing);
                visible[i].Arrange(new Rect(x, y, itemWidth, rowHeight));
            }

            y += rowHeight + RowSpacing;
        }

        return finalSize;
    }
}
