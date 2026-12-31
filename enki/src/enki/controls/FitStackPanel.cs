using System;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace enki.Controls;

/// <summary>Pila vertical que solo enseña los hijos que caben enteros en el alto que recibe.
///
/// Es el panel de las listas del Dashboard (Hoy, tablero, notas recientes, hábitos, fijados…). El
/// Dashboard ya no tiene scroll: cada sección recibe un alto acotado y una lista larga debe adaptarse a
/// él. Un <c>StackPanel</c> mide a sus hijos con alto infinito y los pinta por debajo del borde de la
/// tarjeta; recortarlo sin más dejaría la última fila partida por la mitad. Aquí, en cambio, la primera
/// fila que no cabe entera y todas las siguientes se colocan fuera del área visible y se recortan, así
/// que la lista siempre termina en una fila completa.
///
/// Con alto infinito (medición libre) se comporta igual que un <c>StackPanel</c> vertical, de modo que
/// el alto deseado de la sección sigue reflejando su contenido completo.</summary>
public sealed class FitStackPanel : Panel
{
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<FitStackPanel, double>(nameof(Spacing));

    /// <summary>Filas que pide a su alto natural; con más alto enseña las demás. 0, todas.</summary>
    public static readonly StyledProperty<int> PreferredCountProperty =
        AvaloniaProperty.Register<FitStackPanel, int>(nameof(PreferredCount));

    /// <summary>Filas que la rejilla no puede quitarle antes de recurrir al desplazamiento.</summary>
    public static readonly StyledProperty<int> MinimumCountProperty =
        AvaloniaProperty.Register<FitStackPanel, int>(nameof(MinimumCount), 1);

    /// <summary>Alto de más que puede tomar cada fila cuando caben todas y sobra sitio. 0, ninguno.</summary>
    public static readonly StyledProperty<double> MaxRowStretchProperty =
        AvaloniaProperty.Register<FitStackPanel, double>(nameof(MaxRowStretch));

    static FitStackPanel()
    {
        AffectsMeasure<FitStackPanel>(SpacingProperty, PreferredCountProperty, MinimumCountProperty, MaxRowStretchProperty);
        ClipToBoundsProperty.OverrideDefaultValue<FitStackPanel>(true);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public int PreferredCount
    {
        get => GetValue(PreferredCountProperty);
        set => SetValue(PreferredCountProperty, value);
    }

    public int MinimumCount
    {
        get => GetValue(MinimumCountProperty);
        set => SetValue(MinimumCountProperty, value);
    }

    public double MaxRowStretch
    {
        get => GetValue(MaxRowStretchProperty);
        set => SetValue(MaxRowStretchProperty, value);
    }

    /// <summary>Sonda de alto mínimo de <see cref="DashboardGridPanel"/>: mientras está activa, cada lista
    /// se mide como si solo pudiera enseñar su primera fila. El panel de la rejilla la activa para saber
    /// cuánto ocupa cada sección en su versión más compacta (cabecera, marco y una fila); no basta con
    /// medir con alto 0 porque Avalonia recorta el tamaño deseado al disponible y devolvería 0.</summary>
    [ThreadStatic]
    internal static bool MinimumProbe;

    /// <summary>Hijos visibles que caben enteros en el último arrange; útil para pruebas.</summary>
    public int FittingCount { get; private set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        var childConstraint = new Size(availableSize.Width, double.PositiveInfinity);
        var maxHeight = availableSize.Height;
        var width = 0.0;
        var height = 0.0;
        var placed = 0;
        var full = false;
        var limit = MinimumProbe ? Math.Max(1, MinimumCount)
            : double.IsInfinity(maxHeight) && PreferredCount > 0 ? PreferredCount
            : int.MaxValue;

        foreach (var child in Children)
        {
            // Todas se miden: si luego toca más alto que el natural, el arrange enseña también las demás.
            child.Measure(childConstraint);
            if (full || !child.IsVisible) continue;

            var next = height + (placed > 0 ? Spacing : 0) + child.DesiredSize.Height;
            if (next > maxHeight + 0.5)
            {
                full = true;
                continue;
            }

            height = next;
            width = Math.Max(width, child.DesiredSize.Width);
            placed++;
            full = placed >= limit;
        }

        return new Size(width, height);
    }

    /// <summary>Una lista que se llena tarde (datos cargados en segundo plano, como el desglose del grafo
    /// en "SESIONES") se vuelve a medir con el alto que ya le tocó en el último reparto; si era 0 su alto
    /// deseado sigue siendo 0, no cambia y Avalonia no avisa a los padres, así que la fila de la rejilla
    /// nunca crecía para enseñarla. Al cambiar los hijos se invalida la medida hasta la rejilla del
    /// Dashboard para que vuelva a repartir con el contenido nuevo.</summary>
    protected override void ChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        base.ChildrenChanged(sender, e);
        foreach (var ancestor in this.GetVisualAncestors())
        {
            if (ancestor is not Layoutable layoutable) continue;
            layoutable.InvalidateMeasure();
            if (ancestor is DashboardGridPanel) break;
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var y = 0.0;
        var placed = 0;
        var overflowing = false;
        var stretch = RowStretch(finalSize.Height);

        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;

            var top = y + (placed > 0 ? Spacing : 0);
            var childHeight = child.DesiredSize.Height;

            if (!overflowing && top + childHeight <= finalSize.Height + 0.5)
            {
                child.Arrange(new Rect(0, top, finalSize.Width, childHeight + stretch));
                y = top + childHeight + stretch;
                placed++;
            }
            else
            {
                // Fuera del área visible: el ClipToBounds del panel lo oculta sin dejar media fila.
                overflowing = true;
                child.Arrange(new Rect(0, finalSize.Height + 1, finalSize.Width, childHeight));
            }
        }

        FittingCount = placed;
        return finalSize;
    }

    private double RowStretch(double height)
    {
        if (MaxRowStretch <= 0) return 0;
        var count = 0;
        var total = 0.0;
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            total += (count > 0 ? Spacing : 0) + child.DesiredSize.Height;
            count++;
        }
        return count == 0 ? 0 : Math.Clamp(Math.Floor((height - total) / count), 0, MaxRowStretch);
    }
}
