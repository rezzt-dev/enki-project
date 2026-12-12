using Avalonia.Controls;
using enki.Controls;

namespace enki.Views;

public partial class DashboardView : UserControl
{
    /// <summary>Alto del bloque que no es de la rejilla, aparte de la propia cabecera: Margin superior de
    /// la cabecera (30) y Margin vertical del ItemsControl de secciones (28 + 30). Ver DashboardView.axaml.</summary>
    private const double FixedReserve = 30 + 28 + 30;

    public DashboardView()
    {
        InitializeComponent();
        HeaderBand.SizeChanged += (_, _) => UpdateViewportReserve();
        SectionsItems.LayoutUpdated += (_, _) => UpdateViewportReserve();
    }

    /// <summary>La cabecera comparte ScrollViewer con la rejilla, así que DashboardGridPanel debe descontar
    /// su alto del visible al repartirlo. Ese alto solo depende del ancho (no de la rejilla), así que
    /// actualizarlo no puede encadenar pases de medida.</summary>
    private void UpdateViewportReserve()
    {
        if (SectionsItems.ItemsPanelRoot is not DashboardGridPanel grid) return;
        var reserve = FixedReserve + HeaderBand.Bounds.Height;
        if (System.Math.Abs(grid.ViewportReserve - reserve) > 0.5)
            grid.ViewportReserve = reserve;
    }
}
