using Avalonia;
using Avalonia.Controls;
using enki.Controls;

namespace enki.Views;

/// <summary>Inicio de la mejorada (ver el XAML). Aquí solo está lo que depende del tamaño: cuándo las dos
/// columnas de fábrica se apilan y cuánto alto visible no es de las rejillas.</summary>
public partial class EnhancedDashboardView : UserControl
{
    /// <summary>Por debajo de este ancho la columna estrecha ya no deja leer: se apila bajo la ancha.</summary>
    internal const double TwoColumnsMinWidth = 640;

    public EnhancedDashboardView()
    {
        InitializeComponent();
        Body.SizeChanged += (_, _) => ArrangeColumns();
        LayoutUpdated += (_, _) => ApplyPanels();
    }

    /// <summary>Si las dos columnas de fábrica están apiladas por falta de ancho.</summary>
    internal bool IsStacked { get; private set; }

    private void ArrangeColumns()
    {
        var stacked = Body.Bounds.Width > 0 && Body.Bounds.Width < TwoColumnsMinWidth;
        if (stacked == IsStacked) return;
        IsStacked = stacked;

        Grid.SetColumnSpan(Lead, stacked ? 3 : 1);
        Grid.SetColumn(Aside, stacked ? 0 : 2);
        Grid.SetColumnSpan(Aside, stacked ? 3 : 1);
        Grid.SetRow(Aside, stacked ? 1 : 0);
        Aside.Margin = new Thickness(0, stacked ? 12 : 0, 0, 0);
        ApplyPanels();
    }

    /// <summary>Las rejillas descuentan del alto visible los márgenes del cuerpo. Apiladas, cada columna
    /// mide lo que pide y la página se desplaza: repartir el alto visible a cada una no tendría sentido.</summary>
    private void ApplyPanels()
    {
        var reserve = Body.Margin.Top + Body.Margin.Bottom;
        foreach (var items in new[] { Lead, Aside, Custom })
        {
            if (items.ItemsPanelRoot is not DashboardGridPanel panel) continue;
            if (System.Math.Abs(panel.ViewportReserve - reserve) > 0.5) panel.ViewportReserve = reserve;
            var fill = items == Custom || !IsStacked;
            if (panel.FillHeight != fill) panel.FillHeight = fill;
        }
    }
}
