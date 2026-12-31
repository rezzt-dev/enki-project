using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Medidas de composición y de dibujo de la interfaz (<c>.docs/rework-interfaz/inventario.md</c>):
/// alto fijo sobre el contenido de cada sección, desplazamiento de la barra lateral, filas de la barra de
/// formato y tiempo de dibujo del editor.
///
/// <para>Solo se ejecuta con <c>ENKI_UI_METRICS=&lt;carpeta&gt;</c> y <c>ENKI_GRAPH_PREVIEW</c> definida
/// (Skia real); sin ellas no hace nada. Con <c>ENKI_UI_AUDIT_DESIGN=Enhanced</c> mide la interfaz mejorada. Los datos
/// viven en una carpeta temporal propia.</para></summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class UiMetricsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"enki-ui-metrics-{Guid.NewGuid():N}");

    public UiMetricsTests() => HeadlessApp.EnsureInitialized();

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }

    [Theory]
    [InlineData(980, 620)]
    [InlineData(1320, 820)]
    public void Measure(int width, int height)
    {
        if (Environment.GetEnvironmentVariable("ENKI_UI_METRICS") is not { Length: > 0 } output) return;
        if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is null) return;
        Directory.CreateDirectory(output);

        using var profile = new IsolatedUserProfile(_directory);
        using var context = new UiContext();
        var firstInstance = typeof(SingleInstanceGuard).GetProperty(nameof(SingleInstanceGuard.IsFirstInstance))!;
        var previous = SingleInstanceGuard.IsFirstInstance;
        var previousCulture = enki.Localization.LocalizationService.Instance.CurrentCulture.Name;
        MainWindow? window = null;
        var report = new StringBuilder($"## Ventana {width} × {height}\n\n");
        try
        {
            firstInstance.SetValue(null, true);
            enki.Localization.LocalizationService.Instance.SetLanguage("es-ES");
            var settings = new SettingsService(_directory);
            settings.Settings.Language = "es-ES";
            settings.Settings.Theme = "Dark";
            settings.Settings.UseSubtleAnimations = true;
            settings.Settings.SkillsPanelEnabled = true;
            settings.Settings.Ai.Enabled = true;
            settings.Settings.VaultPath = Path.Combine(_directory, "vault");
            settings.Settings.InterfaceDesign = Environment.GetEnvironmentVariable("ENKI_UI_AUDIT_DESIGN") ?? "Default";
            InterfaceDesignService.Apply(InterfaceDesignService.Parse(settings.Settings.InterfaceDesign));
            SeedVault(settings.Settings.VaultPath);
            File.WriteAllText(Path.Combine(settings.Settings.VaultPath, "Grande.md"), LargeNote(128 * 1024));
            settings.Save();

            window = new MainWindow(settings) { Width = width, Height = height };
            window.Show();
            Spin(300);
            var overlay = window.FindControl<StartupScreen>("StartupOverlay")!;
            var deadline = DateTime.UtcNow.AddSeconds(8);
            while ((overlay.IsVisible || window.DataContext is null) && DateTime.UtcNow < deadline) Spin(100);
            var vm = Assert.IsType<MainWindowViewModel>(window.DataContext);

            MeasureSections(window, vm, report);
            MeasureSidebar(window, report);
            MeasureEditor(window, vm, report);
        }
        finally
        {
            window?.Close();
            Dispatcher.UIThread.RunJobs();
            InterfaceDesignService.Apply(InterfaceDesign.Default);
            firstInstance.SetValue(null, previous);
            enki.Localization.LocalizationService.Instance.SetLanguage(previousCulture);
        }
        File.WriteAllText(Path.Combine(output, $"medidas-{width}x{height}.md"), report.ToString());
    }

    private static void Settle(Window window)
    {
        Spin(500);
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }

    private static double Top(Visual visual, Window window) =>
        visual.TranslatePoint(default, window) is { } point ? Math.Round(point.Y) : double.NaN;

    /// <summary>Alto sobre el contenido: borde superior de la primera fila elástica que va después de la
    /// cabecera (la rejilla que contiene el titular), medido desde arriba de la ventana.</summary>
    private static void MeasureSections(MainWindow window, MainWindowViewModel vm, StringBuilder report)
    {
        report.Append("### Alto sobre el contenido (px desde el borde superior)\n\n");
        report.Append("| Sección | Titular | Contenido |\n| --- | --- | --- |\n");
        foreach (var page in Enum.GetValues<AppPage>().Where(p => p != AppPage.Settings))
        {
            vm.NavigateCommand.Execute(page);
            Settle(window);
            var host = window.GetVisualDescendants().OfType<SectionHost>().First();
            var title = host.GetVisualDescendants().OfType<TextBlock>()
                .FirstOrDefault(t => t.Classes.Contains("page-title") && t.IsEffectivelyVisible);
            if (title is null)
            {
                report.Append($"| {page} | sin titular | — |\n");
                continue;
            }
            report.Append(CultureInfo.InvariantCulture, $"| {page} | {Top(title, window)} | {ContentTop(title, window)} |\n");
        }
        report.Append('\n');
    }

    private static string ContentTop(Control title, Window window)
    {
        for (var child = title; child.GetVisualParent() is Control parent; child = parent)
        {
            if (parent is ScrollViewer)
                return $"desde {Top(parent, window)} (la cabecera se desplaza con el contenido)";
            if (parent is not Grid grid) continue;
            var row = Grid.GetRow(child);
            var star = Enumerable.Range(row + 1, Math.Max(0, grid.RowDefinitions.Count - row - 1))
                .FirstOrDefault(i => grid.RowDefinitions[i].Height.IsStar, -1);
            if (star < 0) continue;
            var tops = grid.Children.Where(c => c.IsEffectivelyVisible && Grid.GetRow(c) == star && c.Bounds.Height > 0)
                .Select(c => Top(c, window) + 0).ToList();
            if (tops.Count > 0) return tops.Min().ToString(CultureInfo.InvariantCulture);
        }
        return "sin fila elástica";
    }

    private static void MeasureSidebar(MainWindow window, StringBuilder report)
    {
        var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Name == "NavScroll");
        var original = window.Height;
        report.Append("### Barra lateral (todas las secciones activas)\n\n");
        report.Append("| Alto de ventana | Lista | Hueco visible | Queda oculto |\n| --- | --- | --- | --- |\n");
        foreach (var height in new[] { 620d, 720d, 820d })
        {
            window.Height = height;
            Settle(window);
            report.Append(CultureInfo.InvariantCulture,
                $"| {height} | {scroll.Extent.Height:0} | {scroll.Viewport.Height:0} | {Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height):0} |\n");
        }
        window.Height = original;
        report.Append('\n');
    }

    private static void MeasureEditor(MainWindow window, MainWindowViewModel vm, StringBuilder report)
    {
        vm.NavigateCommand.Execute(AppPage.Notes);
        report.Append("### Editor\n\n");
        report.Append("| Nota | Panel lateral | Cabecera (alto) | Filas de formato | Alto de la barra | Texto empieza en | Ancho del texto |\n");
        report.Append("| --- | --- | --- | --- | --- | --- | --- |\n");
        var note = vm.Notes!.Notes.First(n => n.Note.Title == "Bienvenida");
        vm.Notes.OpenNote(note.Note);
        var editorViewModel = vm.Notes.ActiveEditor!;
        // La vista pliega el panel en su primera maquetación estrecha: hay que dejarla pasar antes de forzarlo.
        Settle(window);
        var sidePanelAtStart = editorViewModel.IsSidePanelVisible;
        foreach (var sidePanel in new[] { true, false })
        {
            if (editorViewModel.IsSidePanelVisible != sidePanel) editorViewModel.ToggleSidePanelCommand.Execute(null);
            Settle(window);
            var view = window.GetVisualDescendants().OfType<EditorView>().First(v => v.IsEffectivelyVisible);
            // La mejorada junta cabecera y formato en una barra: allí se cuentan las filas de sus botones.
            var bar = view.GetVisualDescendants().OfType<EnhancedEditorBar>().FirstOrDefault();
            Control header = (Control?)bar ?? view.FindControl<Grid>("EditorHeader")!;
            Panel toolbar = bar?.FindControl<StackPanel>("FormatRow") ?? (Panel)view.FindControl<WrapPanel>("FormattingToolbar")!;
            var rows = toolbar.Children.Where(c => c.IsEffectivelyVisible && c.Bounds.Width > 0)
                .Select(c => Math.Round(c.Bounds.Center.Y / 10)).Distinct().Count();
            var editor = view.GetVisualDescendants().OfType<TextEditor>().First();
            report.Append(CultureInfo.InvariantCulture,
                $"| Bienvenida | {(sidePanel ? "sí" : "no")} | {header.Bounds.Height:0} | {(toolbar.IsEffectivelyVisible ? rows : 0)} | {toolbar.Bounds.Height:0} | {Top(editor, window)} | {editor.Bounds.Width:0} |\n");
        }
        if (editorViewModel.IsSidePanelVisible != sidePanelAtStart) editorViewModel.ToggleSidePanelCommand.Execute(null);
        report.Append('\n');

        var large = vm.Notes.Notes.First(n => n.Note.Title == "Nota grande");
        vm.Notes.OpenNote(large.Note);
        Settle(window);
        Settle(window);
        var largeView = window.GetVisualDescendants().OfType<EditorView>().First(v => v.IsEffectivelyVisible);
        var text = largeView.GetVisualDescendants().OfType<TextEditor>().First();

        var lines = text.Document.LineCount;
        var scrolling = Time(window, i => text.ScrollToLine(1 + (i * 97) % lines));
        text.ScrollToLine(1);
        Settle(window);
        var typing = Time(window, _ => text.Document.Insert(text.Document.GetLineByNumber(3).EndOffset, "a"));

        report.Append("### Tiempo de dibujo del editor (nota de 128 KiB, mediana y percentil 95 en ms)\n\n");
        report.Append("| Operación | Maquetar | Maquetar p95 | Pintar la ventana | Pintar p95 |\n| --- | --- | --- | --- | --- |\n");
        foreach (var (name, time) in new[] { ("Desplazar", scrolling), ("Escribir un carácter", typing) })
            report.Append(CultureInfo.InvariantCulture,
                $"| {name} | {time.Layout.Median:0.0} | {time.Layout.P95:0.0} | {time.Paint.Median:0.0} | {time.Paint.P95:0.0} |\n");
    }

    /// <summary>Separa lo que cuesta atender el cambio y maquetarlo de lo que cuesta pintar la ventana entera
    /// por software, que depende sobre todo de su tamaño. Las cinco primeras vueltas calientan el JIT y las
    /// cachés y no cuentan.</summary>
    private static ((double Median, double P95) Layout, (double Median, double P95) Paint) Time(Window window, Action<int> change)
    {
        var layout = new List<double>();
        var paint = new List<double>();
        for (var i = 0; i < 45; i++)
        {
            var watch = Stopwatch.StartNew();
            change(i);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var laidOut = watch.Elapsed.TotalMilliseconds;
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using (window.CaptureRenderedFrame()) { }
            watch.Stop();
            if (i < 5) continue;
            layout.Add(laidOut);
            paint.Add(watch.Elapsed.TotalMilliseconds - laidOut);
        }
        return (Summary(layout), Summary(paint));
    }

    private static (double Median, double P95) Summary(List<double> times)
    {
        times.Sort();
        return (times[times.Count / 2], times[(int)Math.Ceiling(times.Count * 0.95) - 1]);
    }

    private static string LargeNote(int length)
    {
        var text = new StringBuilder("# Nota grande\n\n");
        while (text.Length < length)
            text.Append("## Encabezado ñ\n\nTexto **negrita**, *cursiva* y [[Bienvenida]] con una línea larga que " +
                        "obliga a partir el párrafo dentro de la columna de lectura del editor.\n\n" +
                        "- [ ] Tarea pendiente\n\n| Uno | Dos |\n| --- | ---: |\n| Texto | 12 |\n\n```csharp\nvar dato = 42;\n```\n\n");
        return text.ToString();
    }
}
