using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;

namespace enki.Controls;

/// <summary>Cabecera de sección estrecha: rótulo a la izquierda y acción a la derecha en la misma fila; si no
/// caben los dos enteros (columna estrecha, idiomas largos), la acción pasa a la línea de abajo en vez de
/// recortar el rótulo.</summary>
public sealed class HeadPanel : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var free = new Size(availableSize.Width, double.PositiveInfinity);
        foreach (var child in Children) child.Measure(free);

        var (title, action) = Parts();
        if (title is null) return default;
        var titleSize = title.DesiredSize;
        var actionSize = action?.DesiredSize ?? default;
        var width = titleSize.Width + actionSize.Width;
        return width <= availableSize.Width
            ? new Size(width, Math.Max(titleSize.Height, actionSize.Height))
            : new Size(Math.Max(titleSize.Width, actionSize.Width), titleSize.Height + actionSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (title, action) = Parts();
        if (title is null) return finalSize;
        var titleSize = title.DesiredSize;
        var actionSize = action?.DesiredSize ?? default;

        if (titleSize.Width + actionSize.Width <= finalSize.Width + 0.5)
        {
            title.Arrange(new Rect(0, 0, finalSize.Width - actionSize.Width, finalSize.Height));
            action?.Arrange(new Rect(finalSize.Width - actionSize.Width, 0, actionSize.Width, finalSize.Height));
        }
        else
        {
            title.Arrange(new Rect(0, 0, finalSize.Width, titleSize.Height));
            action?.Arrange(new Rect(0, titleSize.Height, Math.Min(actionSize.Width, finalSize.Width), actionSize.Height));
        }

        return finalSize;
    }

    private (Control? Title, Control? Action) Parts()
    {
        var shown = Children.Where(child => child.IsVisible).ToList();
        return (shown.FirstOrDefault(), shown.Skip(1).FirstOrDefault());
    }
}
