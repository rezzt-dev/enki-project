namespace enki.Views;

/// <summary>Estadísticas de la mejorada: las mismas cifras y gráficos, con la cabecera de una fila y sin una
/// caja por cifra.</summary>
public sealed class EnhancedStatisticsView : StatisticsView
{
    public EnhancedStatisticsView() => Content = new EnhancedStatisticsPage();
}
