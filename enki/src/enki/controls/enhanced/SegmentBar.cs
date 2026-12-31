using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;

namespace enki.Controls;

/// <summary>Barra partida que ocupa todo el ancho: cada hijo mide en proporción a su
/// <c>SegmentBar.Weight</c>, con un hueco entre tramos. Un tramo sin peso no se dibuja.</summary>
public sealed class SegmentBar : Panel
{
    private const double Gap = 2;

    public static readonly AttachedProperty<double> WeightProperty =
        AvaloniaProperty.RegisterAttached<SegmentBar, Control, double>("Weight");

    static SegmentBar() => AffectsParentArrange<SegmentBar>(WeightProperty);

    public static double GetWeight(Control control) => control.GetValue(WeightProperty);
    public static void SetWeight(Control control, double value) => control.SetValue(WeightProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children) child.Measure(availableSize);
        return new Size(0, Children.Select(child => child.DesiredSize.Height).DefaultIfEmpty().Max());
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var shown = Children.Where(child => GetWeight(child) > 0).ToList();
        var total = shown.Sum(GetWeight);
        var free = Math.Max(0, finalSize.Width - Gap * Math.Max(0, shown.Count - 1));
        var x = 0.0;
        foreach (var child in Children)
        {
            var width = GetWeight(child) > 0 ? free * GetWeight(child) / total : 0;
            child.Arrange(new Rect(x, 0, width, finalSize.Height));
            if (width > 0) x += width + Gap;
        }

        return finalSize;
    }
}
