using System.Linq;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using enki.Controls;
using Xunit;

namespace enki.UITests;

/// <summary>El UniformGrid de Avalonia redondea hacia arriba el ancho de cada celda y acumula posiciones con
/// él: con ColumnSpacing y un ancho que no reparte exacto, la última tarjeta acababa más allá del panel y,
/// dentro de una sección del Dashboard (que recorta), perdía el borde derecho — Accesos rápidos.
/// <see cref="SnappedUniformGrid"/> termina siempre dentro del panel.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public class SnappedUniformGridUiTests
{
    public SnappedUniformGridUiTests() => HeadlessApp.EnsureInitialized();

    [Theory]
    [InlineData(1001, 4, 10)]
    [InlineData(1001.5, 4, 10)]
    [InlineData(1693.3, 4, 10)]
    [InlineData(1180.7, 3, 10)]
    [InlineData(427.4, 3, 1)]
    public void LastCell_EndsInsidePanel_AndCellsDoNotOverlap(double width, int columns, double spacing)
    {
        var grid = new SnappedUniformGrid { Columns = columns, ColumnSpacing = spacing, Width = width };
        for (var i = 0; i < columns; i++) grid.Children.Add(new Button { Classes = { "card" }, Content = "X" });
        var window = new Window { Content = new Border { Child = grid, HorizontalAlignment = HorizontalAlignment.Left }, Width = 1900, Height = 200 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var bounds = grid.Children.Select(c => c.Bounds).ToList();
        Assert.True(bounds[^1].Right <= grid.Bounds.Width, $"última celda {bounds[^1].Right} > panel {grid.Bounds.Width}");
        Assert.True(bounds[^1].Right >= grid.Bounds.Width - 1, $"última celda {bounds[^1].Right} deja hueco en {grid.Bounds.Width}");
        for (var i = 1; i < bounds.Count; i++)
            Assert.True(bounds[i].X - bounds[i - 1].Right >= spacing - 1, $"celdas {i - 1} y {i} solapan");
    }

    [Fact]
    public void HiddenChildren_DoNotTakeACell()
    {
        var grid = new SnappedUniformGrid { Columns = 3, ColumnSpacing = 10, Width = 900 };
        var hidden = new Button { IsVisible = false };
        grid.Children.Add(hidden);
        for (var i = 0; i < 3; i++) grid.Children.Add(new Button { HorizontalAlignment = HorizontalAlignment.Stretch });
        var window = new Window { Content = new Border { Child = grid, HorizontalAlignment = HorizontalAlignment.Left }, Width = 1900, Height = 200 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0, grid.Children[1].Bounds.X);
        Assert.Equal(grid.Bounds.Width, grid.Children[3].Bounds.Right);
    }
}
