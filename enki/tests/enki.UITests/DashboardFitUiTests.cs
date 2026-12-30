using System;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.Controls;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;

namespace enki.UITests;

/// <summary>El Dashboard se ajusta al alto visible: si las secciones caben en su versión compacta, la
/// rejilla ocupa exactamente ese alto y no hay nada que desplazar; si no caben, vuelve a medir por
/// contenido y el ScrollViewer desplaza. Monta la ventana real con un vault desechable lleno de notas
/// (para que las listas tengan más filas de las que caben) y comprueba ambos casos.
///
/// Con <c>ENKI_GRAPH_PREVIEW</c> apuntando a una carpeta, guarda además capturas para revisarlas a ojo.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class DashboardFitUiTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"enki-dashboard-fit-{Guid.NewGuid():N}");

    public DashboardFitUiTests() => HeadlessApp.EnsureInitialized();

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }

    private sealed class UiContext : IDisposable
    {
        private readonly SynchronizationContext? _original = SynchronizationContext.Current;
        public UiContext() => SynchronizationContext.SetSynchronizationContext(new AvaloniaSynchronizationContext());
        public void Dispose() => SynchronizationContext.SetSynchronizationContext(_original);
    }

    private static void Spin(int milliseconds)
    {
        var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < until)
        {
            Thread.Sleep(20);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private const string CustomThreeRows =
        "{\"DashboardLayoutStyle\":\"Custom\",\"DashboardGridRows\":3,\"DashboardGridColumns\":6," +
        "\"DashboardHiddenSections\":[\"RecentNotes\",\"Activity\",\"Habits\",\"Pinned\",\"Rediscover\"]," +
        "\"DashboardCustomLayout\":{\"QuickAccess\":[0,0,1,6],\"Vault\":[1,0,1,2],\"BoardTasks\":[1,2,1,4]," +
        "\"Sessions\":[2,0,1,2],\"Today\":[2,2,1,4]}}";

    /// <summary>Una rejilla de pocas filas llena exactamente el alto visible: nada que desplazar.</summary>
    [Theory]
    [InlineData(1320, 820)]
    [InlineData(1180, 780)]
    [InlineData(1600, 1000)]
    public void Dashboard_FewRows_FillsWindowWithoutScrolling(int width, int height)
    {
        Run(width, height, CustomThreeRows, "custom", (scroller, grid) =>
        {
            Assert.True(grid.IsFillingHeight);
            Assert.True(scroller.Extent.Height <= scroller.Viewport.Height + 1,
                $"Contenido de {scroller.Extent.Height:0.#} en un alto visible de {scroller.Viewport.Height:0.#}.");
            foreach (var section in grid.Children.OfType<ContentPresenter>().Where(c => c.IsVisible))
                Assert.True(section.Bounds.Bottom <= grid.Bounds.Height + 0.5,
                    $"La sección {section.Content?.GetType().Name} se sale de la rejilla.");
        });
    }

    /// <summary>Con alto de sobra las filas quedan a su alto natural (sin bandas vacías dentro de las
    /// tarjetas) y el bloque cabecera + rejilla se centra: el aire sobrante queda a partes iguales encima
    /// y debajo, y la cabecera sigue pegada a las secciones.</summary>
    [Fact]
    public void Dashboard_SpareHeight_CentersBlockWithNaturalRows()
    {
        Run(1600, 1000, CustomThreeRows, "custom", (scroller, grid) =>
        {
            Assert.True(grid.IsNaturalHeight);
            Assert.True(scroller.Extent.Height <= scroller.Viewport.Height + 1);

            var block = Assert.IsAssignableFrom<Control>(scroller.Content);
            var above = block.Bounds.Top;
            var below = scroller.Viewport.Height - block.Bounds.Bottom;
            Assert.True(above > 0, $"Sin aire encima del bloque ({above:0.#}).");
            Assert.True(Math.Abs(above - below) <= 1, $"Aire desigual: {above:0.#} arriba y {below:0.#} abajo.");

            var header = block.GetVisualChildren().OfType<Control>().First();
            var gap = grid.TranslatePoint(new Point(0, 0), block)!.Value.Y - header.Bounds.Bottom;
            Assert.InRange(gap, 0, 40);
        });
    }

    /// <summary>Con "Ajustar las secciones a su contenido" desactivado, las filas vuelven a estirarse
    /// hasta llenar el alto visible, como antes de existir el ajuste.</summary>
    [Fact]
    public void Dashboard_FitToContentOff_StretchesRowsToFillWindow()
    {
        Run(1600, 1000, CustomThreeRows, "custom-fill", (scroller, grid) =>
        {
            var vm = Assert.IsType<DashboardViewModel>(grid.DataContext);
            vm.FitToContent = false;
            scroller.UpdateLayout();
            Assert.True(grid.IsFillingHeight);
            Assert.False(grid.IsNaturalHeight);
            Assert.True(Math.Abs(scroller.Extent.Height - scroller.Viewport.Height) <= 1,
                $"Contenido de {scroller.Extent.Height:0.#} en un alto visible de {scroller.Viewport.Height:0.#}.");
        });
    }

    /// <summary>La plantilla Clásica con todas las secciones apiladas no cabe en una ventana baja: el panel
    /// renuncia a rellenar y el ScrollViewer desplaza, sin aplastar ninguna sección.</summary>
    [Fact]
    public void Dashboard_TooManyRows_FallsBackToScrolling()
    {
        Run(980, 620, null, "classic", (scroller, grid) =>
        {
            Assert.False(grid.IsFillingHeight);
            Assert.True(scroller.Extent.Height > scroller.Viewport.Height);
        });
    }

    private void Run(int width, int height, string? vaultSettingsJson, string name, Action<ScrollViewer, DashboardGridPanel> check)
    {
        using var context = new UiContext();
        var firstInstance = typeof(SingleInstanceGuard).GetProperty(nameof(SingleInstanceGuard.IsFirstInstance))!;
        var previous = SingleInstanceGuard.IsFirstInstance;
        var previousCulture = enki.Localization.LocalizationService.Instance.CurrentCulture.Name;
        MainWindow? window = null;
        try
        {
            firstInstance.SetValue(null, true);
            enki.Localization.LocalizationService.Instance.SetLanguage("es-ES");
            var settings = new SettingsService(_directory);
            settings.Settings.Language = "es-ES";
            settings.Settings.VaultPath = Path.Combine(_directory, "vault");
            Directory.CreateDirectory(settings.Settings.VaultPath);
            for (var i = 0; i < 30; i++)
                File.WriteAllText(Path.Combine(settings.Settings.VaultPath, $"Nota de prueba {i:00}.md"),
                    $"# Nota {i}\n\nUn párrafo de ejemplo con texto suficiente para la vista previa de la tarjeta destacada del diseño.\n");
            if (vaultSettingsJson is not null)
            {
                Directory.CreateDirectory(Path.Combine(settings.Settings.VaultPath, ".enki"));
                File.WriteAllText(Path.Combine(settings.Settings.VaultPath, ".enki", "settings.json"), vaultSettingsJson);
            }
            settings.Save();

            window = new MainWindow(settings) { Width = width, Height = height };
            window.Show();
            var overlay = window.FindControl<StartupScreen>("StartupOverlay")!;
            var deadline = DateTime.UtcNow.AddSeconds(8);
            while ((overlay.IsVisible || window.DataContext is null) && DateTime.UtcNow < deadline) Spin(100);
            var vm = Assert.IsType<MainWindowViewModel>(window.DataContext);
            vm.NavigateCommand.Execute(AppPage.Dashboard);
            Spin(600);
            window.UpdateLayout();

            var dashboard = window.GetVisualDescendants().OfType<DashboardView>().Single();
            var grid = dashboard.GetVisualDescendants().OfType<DashboardGridPanel>().Single();
            var scroller = dashboard.GetVisualDescendants().OfType<ScrollViewer>().Single();
            if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is { Length: > 0 } preview)
            {
                Directory.CreateDirectory(preview);
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(preview, $"dashboard-fit-{name}-{width}x{height}.png"), PngBitmapEncoderOptions.Default);
            }

            check(scroller, grid);

        }
        finally
        {
            window?.Close();
            firstInstance.SetValue(null, previous);
            enki.Localization.LocalizationService.Instance.SetLanguage(previousCulture);
        }
    }
}
