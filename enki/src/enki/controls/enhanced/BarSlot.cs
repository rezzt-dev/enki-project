using System;
using Avalonia;
using Avalonia.Controls;

namespace enki.Controls;

/// <summary>Hueco de una barra vertical: su hijo se apoya abajo y mide <see cref="Value"/> sobre
/// <see cref="Maximum"/> del alto que haya, así que la gráfica crece con su tarjeta. <see cref="Header"/>
/// reserva alto para lo que el hijo lleve encima de la barra, como su cifra.</summary>
public sealed class BarSlot : Decorator
{
    private const double NaturalHeight = 64;

    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<BarSlot, double>(nameof(Value));
    public static readonly StyledProperty<double> MaximumProperty = AvaloniaProperty.Register<BarSlot, double>(nameof(Maximum), 52);
    public static readonly StyledProperty<double> HeaderProperty = AvaloniaProperty.Register<BarSlot, double>(nameof(Header));

    static BarSlot()
    {
        AffectsArrange<BarSlot>(ValueProperty, MaximumProperty);
        AffectsMeasure<BarSlot>(HeaderProperty);
    }

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Child?.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        return new Size(Child?.DesiredSize.Width ?? 0, NaturalHeight + Header);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var share = Maximum > 0 ? Math.Clamp(Value / Maximum, 0, 1) : 0;
        var height = Header + Math.Round(share * Math.Max(0, finalSize.Height - Header));
        Child?.Arrange(new Rect(0, finalSize.Height - height, finalSize.Width, height));
        return finalSize;
    }
}
