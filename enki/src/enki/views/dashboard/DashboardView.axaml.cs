using Avalonia.Controls;
using Avalonia.Layout;
using enki.Controls;
using enki.ViewModels;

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

    /// <summary>Una sola sección del Dashboard pintada fuera del panel, para la vista previa de widgets de
    /// Ajustes › Inicio. Es un <see cref="DashboardView"/> de verdad — con sus plantillas de sección, estilos
    /// y recursos, y con <paramref name="dashboard"/> como contexto para los enlaces
    /// <c>$parent[UserControl]</c> de las plantillas — en el que la cabecera y la rejilla se sustituyen por
    /// la sección sola. Así la vista previa no es un dibujo aparte que pueda desfasarse del widget real.</summary>
    public static UserControl CreateWidgetPreview(DashboardViewModel dashboard, DashboardSectionViewModel section)
    {
        // Con la mejorada, la vista previa sale de su Inicio: enseña lo mismo que se verá.
        var view = DesignViews.CreateEnhanced(typeof(DashboardViewModel)) as UserControl ?? new DashboardView();
        view.DataContext = dashboard;
        view.Content = new ContentControl
        {
            Content = section,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            ClipToBounds = true
        };
        return view;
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
