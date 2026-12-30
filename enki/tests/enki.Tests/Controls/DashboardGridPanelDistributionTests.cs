using enki.Controls;
using Xunit;

namespace enki.Tests.Controls;

/// <summary>Reparto del alto visible entre las filas del Dashboard (<see cref="DashboardGridPanel"/> con
/// FillHeight): estirar cuando sobra, encoger lo encogible cuando falta y no aplastar nada si ni los
/// mínimos caben.</summary>
public sealed class DashboardGridPanelDistributionTests
{
    [Fact]
    public void Distribute_WhenEverythingFits_StretchesProportionallyToFillTheHeight()
    {
        var result = DashboardGridPanel.DistributeHeights([100, 300], [100, 200], 800);

        Assert.Equal(200, result[0], 3);
        Assert.Equal(600, result[1], 3);
    }

    [Fact]
    public void Distribute_WhenShort_KeepsMinimumsAndSharesTheRestFairly()
    {
        // Mínimos 100 + 100, faltan 40 y 400 respectivamente; sobran 200 tras los mínimos: la fila que
        // pide poco lo recibe entero (40) y la otra se queda con el resto (160).
        var result = DashboardGridPanel.DistributeHeights([140, 500], [100, 100], 400);

        Assert.Equal(140, result[0], 3);
        Assert.Equal(260, result[1], 3);
    }

    [Fact]
    public void Distribute_WhenEvenMinimumsDoNotFit_KeepsTopRowsWholeInsteadOfSquashingAll()
    {
        var result = DashboardGridPanel.DistributeHeights([100, 200, 200], [100, 150, 150], 300);

        Assert.Equal(100, result[0], 3);
        Assert.Equal(150, result[1], 3);
        Assert.Equal(50, result[2], 3);
    }

    [Fact]
    public void Distribute_EmptyRows_SplitTheHeightEvenly()
    {
        var result = DashboardGridPanel.DistributeHeights([0, 0], [0, 0], 300);

        Assert.Equal(150, result[0], 3);
        Assert.Equal(150, result[1], 3);
    }
}
