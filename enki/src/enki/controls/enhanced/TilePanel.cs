using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;

namespace enki.Controls;

/// <summary>Fichas de igual ancho que llenan la celda: caben tantas columnas como permita
/// <see cref="MinTileWidth"/>, sin dejar una última fila coja si se puede evitar, y el alto sobrante se reparte
/// entre las filas. Con menos alto del que pide enseña solo las filas enteras, como <see cref="FitStackPanel"/>,
/// salvo con <see cref="KeepsAllRows"/>.</summary>
public sealed class TilePanel : Panel
{
    public static readonly StyledProperty<double> MinTileWidthProperty =
        AvaloniaProperty.Register<TilePanel, double>(nameof(MinTileWidth), 160);

    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<TilePanel, double>(nameof(Spacing), 8);

    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<TilePanel, int>(nameof(MaxColumns), int.MaxValue);

    public static readonly StyledProperty<bool> KeepsAllRowsProperty =
        AvaloniaProperty.Register<TilePanel, bool>(nameof(KeepsAllRows));

    static TilePanel()
    {
        AffectsMeasure<TilePanel>(MinTileWidthProperty, SpacingProperty, MaxColumnsProperty, KeepsAllRowsProperty);
        ClipToBoundsProperty.OverrideDefaultValue<TilePanel>(true);
    }

    public double MinTileWidth
    {
        get => GetValue(MinTileWidthProperty);
        set => SetValue(MinTileWidthProperty, value);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public int MaxColumns
    {
        get => GetValue(MaxColumnsProperty);
        set => SetValue(MaxColumnsProperty, value);
    }

    public bool KeepsAllRows
    {
        get => GetValue(KeepsAllRowsProperty);
        set => SetValue(KeepsAllRowsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var shown = Shown();
        if (shown.Count == 0) return default;

        var width = double.IsInfinity(availableSize.Width)
            ? Math.Min(shown.Count, MaxColumns) * (MinTileWidth + Spacing) - Spacing
            : availableSize.Width;
        var columns = ColumnsFor(width, shown.Count);
        var tile = Math.Max(0, (width - Spacing * (columns - 1)) / columns);
        foreach (var child in shown) child.Measure(new Size(tile, double.PositiveInfinity));

        var rows = RowHeights(shown, columns);
        var count = KeepsAllRows ? rows.Count : FitStackPanel.MinimumProbe ? 1 : FittingRows(rows, availableSize.Height);
        return new Size(width, Total(rows, count));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var shown = Shown();
        if (shown.Count == 0) return finalSize;

        var columns = ColumnsFor(finalSize.Width, shown.Count);
        var rows = RowHeights(shown, columns);
        var count = KeepsAllRows ? rows.Count : FittingRows(rows, finalSize.Height);
        var extra = count > 0 ? Math.Max(0, finalSize.Height - Total(rows, count)) / count : 0;

        // Bordes a píxel entero: con un ancho fraccionario el borde derecho de la última ficha se recortaba.
        double Edge(int column, int count) => Math.Floor(column * (finalSize.Width + Spacing) / count);

        var y = 0.0;
        for (var row = 0; row < rows.Count; row++)
        {
            var visible = row < count;
            var top = visible ? Math.Round(y) : finalSize.Height + 1;
            var height = visible ? Math.Round(y + rows[row] + extra) - top : rows[row];
            // Una última fila incompleta reparte también todo el ancho.
            var tiles = Math.Min(columns, shown.Count - row * columns);
            for (var column = 0; column < tiles; column++)
                shown[row * columns + column].Arrange(new Rect(Edge(column, tiles), top,
                    Math.Max(0, Edge(column + 1, tiles) - Edge(column, tiles) - Spacing), height));
            y += rows[row] + extra + Spacing;
        }

        return finalSize;
    }

    private List<Control> Shown() => Children.Where(child => child.IsVisible).ToList();

    private static List<double> RowHeights(List<Control> shown, int columns) =>
        shown.Chunk(columns).Select(row => row.Max(child => child.DesiredSize.Height)).ToList();

    private double Total(List<double> rows, int count) => rows.Take(count).Sum() + Spacing * Math.Max(0, count - 1);

    private int FittingRows(List<double> rows, double height)
    {
        var count = 0;
        while (count < rows.Count && Total(rows, count + 1) <= height + 0.5) count++;
        return count;
    }

    /// <summary>Las columnas que caben; si dejan la última fila a medias, el mayor número menor que sí la
    /// completa (4 fichas en 2 y 2, no en 3 y 1).</summary>
    private int ColumnsFor(double width, int count)
    {
        var fit = Math.Clamp((int)((width + Spacing) / (MinTileWidth + Spacing)), 1, Math.Clamp(MaxColumns, 1, count));
        for (var columns = fit; columns > 1; columns--)
            if (count % columns == 0) return columns;
        return fit;
    }
}
