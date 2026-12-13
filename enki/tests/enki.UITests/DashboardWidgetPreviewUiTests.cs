using System;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;

namespace enki.UITests;

/// <summary>Ajustes › Inicio: la ventana de vista previa pinta el widget real (plantilla de
/// <see cref="DashboardView"/> con los datos del vault) al ancho por defecto, aunque el widget no esté en el
/// panel, y el catálogo lista lo que se puede añadir. Monta la ventana real con un vault desechable.
///
/// Con <c>ENKI_GRAPH_PREVIEW</c> apuntando a una carpeta, guarda además capturas para revisarlas a ojo.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class DashboardWidgetPreviewUiTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"enki-widget-preview-{Guid.NewGuid():N}");

    public DashboardWidgetPreviewUiTests() => HeadlessApp.EnsureInitialized();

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

    [Theory]
    [InlineData("VaultTags")]
    [InlineData("Week")]
    [InlineData("BoardTasks")]
    public void WidgetPreview_RendersRealSection_AtDefaultWidth(string key)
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
            for (var i = 0; i < 12; i++)
                File.WriteAllText(Path.Combine(settings.Settings.VaultPath, $"Nota {i:00}.md"),
                    $"# Nota {i}\n\nTexto de ejemplo #proyecto #idea{i % 3}.\n");
            settings.Save();

            window = new MainWindow(settings) { Width = 1400, Height = 900 };
            window.Show();
            var overlay = window.FindControl<StartupScreen>("StartupOverlay")!;
            var deadline = DateTime.UtcNow.AddSeconds(8);
            while ((overlay.IsVisible || window.DataContext is null) && DateTime.UtcNow < deadline) Spin(100);
            var vm = Assert.IsType<MainWindowViewModel>(window.DataContext);
            vm.NavigateCommand.Execute(AppPage.Settings);
            var settingsVm = Assert.IsType<SettingsViewModel>(vm.Settings);
            settingsVm.SelectedSection = SettingsSection.Dashboard;
            Spin(500);
            window.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("dashboard-section-row")).BringIntoView();
            Spin(300);
            Capture(window, "widget-active-list");
            var catalogCard = window.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("dashboard-catalog-card"));
            catalogCard.BringIntoView();
            Spin(300);
            Capture(window, "widget-catalog");

            settingsVm.OpenDashboardWidgetPreviewCommand.Execute(key);
            Spin(800);
            window.UpdateLayout();

            var preview = Assert.IsType<DashboardWidgetPreviewViewModel>(settingsVm.DashboardWidgetPreview);
            Assert.True(preview.HasSection);
            var host = TopLevel.GetTopLevel(window)!.GetVisualDescendants().OfType<DashboardWidgetPreviewHost>()
                .Concat(FindInPopups(window))
                .First(h => h.IsVisible);
            var view = Assert.IsType<DashboardView>(host.Child);
            Assert.Same(vm.Dashboard, view.DataContext);
            Assert.Equal(preview.PreviewWidth, host.Bounds.Width, 1);
            // La plantilla de la sección se ha resuelto: hay texto pintado dentro, no un ContentControl vacío.
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => !string.IsNullOrWhiteSpace(t.Text) && t.IsEffectivelyVisible);
            Capture(window, $"widget-preview-{key}");

            settingsVm.CloseDashboardWidgetPreviewCommand.Execute(null);
            Assert.False(settingsVm.IsDashboardWidgetPreviewOpen);
        }
        finally
        {
            window?.Close();
            firstInstance.SetValue(null, previous);
            enki.Localization.LocalizationService.Instance.SetLanguage(previousCulture);
        }
    }

    /// <summary>El modal vive en un Popup (capa superpuesta), que no cuelga del árbol visual de la ventana.</summary>
    private static System.Collections.Generic.IEnumerable<DashboardWidgetPreviewHost> FindInPopups(Window window) =>
        window.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Popup>()
            .Where(p => p.Child is not null)
            .SelectMany(p => p.Child!.GetVisualDescendants().OfType<DashboardWidgetPreviewHost>());

    private static void Capture(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var frame = window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(folder, $"{name}.png"), PngBitmapEncoderOptions.Default);
    }
}
