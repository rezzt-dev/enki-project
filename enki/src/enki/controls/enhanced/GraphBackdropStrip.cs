using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace enki.Controls;

/// <summary>Prolonga hacia arriba el fondo del grafo de sesiones —color, rejilla de puntos y halo— por detrás
/// de su barra de controles. El lienzo, web o nativo, pinta ese fondo desde su propia esquina y en proporción a
/// su tamaño; aquí se continúa con esa misma geometría para que no haya costura. No se le puede poner la barra
/// encima porque el navegador es una ventana nativa y la taparía.</summary>
public sealed class GraphBackdropStrip : Control
{
    private readonly Control _canvas;

    /// <param name="canvas">El lienzo del grafo, justo debajo de la franja y con su mismo ancho.</param>
    public GraphBackdropStrip(Control canvas)
    {
        _canvas = canvas;
        IsHitTestVisible = false;
        ClipToBounds = true;
        _canvas.SizeChanged += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
        ResourcesChanged += (_, _) => InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var strip = new Rect(Bounds.Size);
        if (Find("AppBackgroundAltBrush") is IBrush background) context.FillRectangle(background, strip);
        if (Find("GraphBackdropDotsBrush") is DrawingBrush dots) context.FillRectangle(Continue(dots, strip.Height), strip);
        if (Find("GraphBackdropBloomBrush") is RadialGradientBrush bloom)
            context.FillRectangle(Continue(bloom, _canvas.Bounds.Size, strip.Height), strip);
    }

    private object? Find(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) ? value : null;

    // La rejilla empieza en la esquina del lienzo: en la franja hay que desfasarla lo que mide de alto.
    private static DrawingBrush Continue(DrawingBrush dots, double stripHeight)
    {
        var tile = dots.DestinationRect.Rect;
        return new DrawingBrush(dots.Drawing!)
        {
            TileMode = dots.TileMode,
            Stretch = dots.Stretch,
            SourceRect = dots.SourceRect,
            DestinationRect = new RelativeRect(tile.X, stripHeight % tile.Height, tile.Width, tile.Height,
                RelativeUnit.Absolute),
        };
    }

    // El halo se mide sobre el lienzo, no sobre la franja: centro y radios pasan a absolutos.
    private static RadialGradientBrush Continue(RadialGradientBrush bloom, Size canvas, double stripHeight)
    {
        var center = new RelativePoint(canvas.Width * bloom.Center.Point.X,
            stripHeight + canvas.Height * bloom.Center.Point.Y, RelativeUnit.Absolute);
        return new RadialGradientBrush
        {
            GradientStops = bloom.GradientStops,
            Opacity = bloom.Opacity,
            Center = center,
            GradientOrigin = center,
            RadiusX = new RelativeScalar(Math.Max(1, canvas.Width * bloom.RadiusX.Scalar), RelativeUnit.Absolute),
            RadiusY = new RelativeScalar(Math.Max(1, canvas.Height * bloom.RadiusY.Scalar), RelativeUnit.Absolute),
        };
    }
}
