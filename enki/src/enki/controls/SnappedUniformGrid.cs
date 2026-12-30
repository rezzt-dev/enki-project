using System;
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace enki.Controls;

/// <summary><see cref="UniformGrid"/> que coloca cada borde de celda en un píxel entero del dispositivo.
///
/// El <c>UniformGrid</c> de Avalonia redondea hacia arriba el ancho de cada celda y suma las posiciones con
/// ese ancho ya redondeado, así que con <c>ColumnSpacing</c> y un ancho que no reparte exacto la última
/// celda termina hasta un píxel por cada columna más allá del panel. Dentro de una sección del Dashboard,
/// que recorta su contenido, eso se comía el borde derecho de la última tarjeta (Accesos rápidos,
/// Módulos). Aquí cada borde se calcula sobre el reparto exacto y se ajusta hacia abajo, así que la última
/// celda acaba justo en el borde del panel. La medición es la del <c>UniformGrid</c> original.</summary>
public class SnappedUniformGrid : UniformGrid
{
    protected override Type StyleKeyOverride => typeof(UniformGrid);

    protected override Size ArrangeOverride(Size finalSize)
    {
        var visible = 0;
        foreach (var child in Children)
            if (child.IsVisible) visible++;

        var firstColumn = Math.Max(0, FirstColumn);
        var columns = Columns > 0 ? Columns : Math.Max(1, (int)Math.Ceiling(Math.Sqrt(visible)));
        if (firstColumn >= columns) firstColumn = 0;
        var rows = Rows > 0 ? Rows : Math.Max(1, (int)Math.Ceiling((visible + firstColumn) / (double)columns));

        var cellWidth = Math.Max(0, (finalSize.Width - ColumnSpacing * (columns - 1)) / columns);
        var cellHeight = Math.Max(0, (finalSize.Height - RowSpacing * (rows - 1)) / rows);
        var scale = LayoutHelper.GetLayoutScale(this);
        double Snap(double value) => Math.Floor(value * scale + 1e-6) / scale;

        var index = firstColumn;
        foreach (var child in Children)
        {
            if (!child.IsVisible)
            {
                child.Arrange(default);
                continue;
            }

            var column = index % columns;
            var row = index / columns;
            var left = Snap(column * (cellWidth + ColumnSpacing));
            var right = Snap(column * (cellWidth + ColumnSpacing) + cellWidth);
            var top = Snap(row * (cellHeight + RowSpacing));
            var bottom = Snap(row * (cellHeight + RowSpacing) + cellHeight);
            child.Arrange(new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top)));
            index++;
        }

        return finalSize;
    }
}
