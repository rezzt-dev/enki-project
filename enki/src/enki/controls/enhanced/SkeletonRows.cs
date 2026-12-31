using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using enki.Localization;

namespace enki.Controls;

/// <summary>Carga: durante 300 ms no dibuja nada; después, filas fantasma del alto que tendrá el contenido.
/// No se anima, así que en reposo no redibuja.</summary>
public sealed class SkeletonRows : Control
{
    /// <summary>Por debajo de esta espera no se enseña nada.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(300);

    public static readonly StyledProperty<int> RowsProperty =
        AvaloniaProperty.Register<SkeletonRows, int>(nameof(Rows), 3);

    public static readonly StyledProperty<double> RowHeightProperty =
        AvaloniaProperty.Register<SkeletonRows, double>(nameof(RowHeight), 32);

    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<SkeletonRows, IBrush?>(nameof(Fill));

    private DispatcherTimer? _timer;

    static SkeletonRows()
    {
        AffectsMeasure<SkeletonRows>(RowsProperty, RowHeightProperty);
        AffectsRender<SkeletonRows>(FillProperty);
    }

    public int Rows
    {
        get => GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    public double RowHeight
    {
        get => GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Verdadero cuando ya ha pasado la espera y las filas se dibujan.</summary>
    public bool IsShowing { get; private set; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        IsShowing = false;
        AutomationProperties.SetName(this, LocalizationService.Instance["Common_Loading"]);
        _timer = new DispatcherTimer { Interval = Delay };
        _timer.Tick += (_, _) =>
        {
            _timer?.Stop();
            IsShowing = true;
            InvalidateVisual();
        };
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer?.Stop();
        _timer = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 240 : availableSize.Width, Rows * RowHeight);

    public override void Render(DrawingContext context)
    {
        if (!IsShowing || Fill is not { } fill) return;
        for (var row = 0; row < Rows; row++)
        {
            // Dos barras por fila, de anchos alternos, como un título y su dato.
            var top = row * RowHeight + (RowHeight - 8) / 2;
            var title = Bounds.Width * (row % 2 == 0 ? 0.5 : 0.35);
            context.FillRectangle(fill, new Rect(0, top, title, 8));
            context.FillRectangle(fill, new Rect(Bounds.Width - 48, top, 48, 8));
        }
    }
}
