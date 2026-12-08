using System;
using System.IO;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;

namespace enki.UITests;

/// <summary>Arnés de capturas de la auditoría de interfaz (<c>.docs/agent-docs/ui-ux-audit.md</c>): monta la
/// ventana real con un vault desechable, recorre todas las secciones y guarda una captura de cada una en
/// tema oscuro y claro, a tamaño de diseño y al mínimo declarado de la ventana.
///
/// Solo se ejecuta con <c>ENKI_UI_AUDIT=&lt;carpeta&gt;</c> y <c>ENKI_GRAPH_PREVIEW</c> definida (Skia real);
/// sin esas variables no hace nada, así que no altera la suite normal. Los datos viven en una carpeta
/// temporal propia y nunca tocan el vault ni los ajustes reales del usuario.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class UiAuditCaptureTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"enki-ui-audit-{Guid.NewGuid():N}");

    public UiAuditCaptureTests() => HeadlessApp.EnsureInitialized();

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

    private static void SeedVault(string vault)
    {
        Directory.CreateDirectory(Path.Combine(vault, "Proyectos"));
        Directory.CreateDirectory(Path.Combine(vault, "Diario"));
        File.WriteAllText(Path.Combine(vault, "Bienvenida.md"),
            "# Bienvenida\n\nUna nota de ejemplo con **negrita**, *cursiva* y un [[Plan de diseño]].\n\n" +
            "- [ ] Revisar la tipografía\n- [x] Ajustar el contraste\n\n> Cita breve para comprobar el sangrado.\n\n" +
            "```csharp\nvar año = 2026;\n```\n\n| Columna | Valor |\n| --- | --- |\n| Tamaño | 12 |\n");
        File.WriteAllText(Path.Combine(vault, "Proyectos", "Plan de diseño.md"),
            "---\ntags: [diseño, interfaz]\n---\n# Plan de diseño\n\nRevisión de la interfaz completa con un título " +
            "especialmente largo para comprobar truncados y ajustes de línea en tarjetas y pestañas.\n\n#diseño #interfaz\n");
        File.WriteAllText(Path.Combine(vault, "Proyectos", "Reunión de equipo con un nombre muy largo que no cabe.md"),
            "# Reunión\n\nAcuerdos y siguientes pasos.\n");
        File.WriteAllText(Path.Combine(vault, "Diario", "2026-11-25.md"), "# 25 de noviembre\n\nNotas del día.\n");
    }

    [Theory]
    [InlineData("dark", 1320, 820)]
    [InlineData("light", 1320, 820)]
    [InlineData("dark", 980, 620)]
    public void CaptureEverySection(string theme, int width, int height)
    {
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is not { Length: > 0 } output) return;
        if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is null) return;
        Directory.CreateDirectory(output);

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
            settings.Settings.Theme = theme == "light" ? "Light" : "Dark";
            settings.Settings.UseSubtleAnimations = true;
            // ENKI_UI_AUDIT_SHAPE=Rounded captura el modo Redondeado; sin ella, el Cuadrado de siempre.
            settings.Settings.InterfaceCornerStyle = Environment.GetEnvironmentVariable("ENKI_UI_AUDIT_SHAPE") ?? "Square";
            ShapeService.Apply(ShapeService.Parse(settings.Settings.InterfaceCornerStyle));
            settings.Settings.SkillsPanelEnabled = true;
            settings.Settings.Ai.Enabled = true;
            settings.Settings.VaultPath = Path.Combine(_directory, "vault");
            SeedVault(settings.Settings.VaultPath);
            settings.Save();

            window = new MainWindow(settings) { Width = width, Height = height };
            window.Show();
            Spin(300);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using (var startup = window.CaptureRenderedFrame())
                startup?.Save(Path.Combine(output, $"{theme}-{width}x{height}-00-startup.png"), PngBitmapEncoderOptions.Default);
            var overlay = window.FindControl<StartupScreen>("StartupOverlay")!;
            var deadline = DateTime.UtcNow.AddSeconds(8);
            while ((overlay.IsVisible || window.DataContext is null) && DateTime.UtcNow < deadline) Spin(100);
            var vm = Assert.IsType<MainWindowViewModel>(window.DataContext);

            void Capture(string name)
            {
                Spin(500);
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(output, $"{theme}-{width}x{height}-{name}.png"), PngBitmapEncoderOptions.Default);
            }

            foreach (var page in new[]
            {
                AppPage.Dashboard, AppPage.Notes, AppPage.Files, AppPage.Skills, AppPage.Sessions, AppPage.Kanban,
                AppPage.Calendar, AppPage.Habits, AppPage.Statistics, AppPage.Reminders, AppPage.Notifications,
                AppPage.TagManager, AppPage.Trash, AppPage.Assistant
            })
            {
                vm.NavigateCommand.Execute(page);
                Capture(page.ToString().ToLowerInvariant());
            }
            vm.OpenSettingsCommand.Execute(null);
            Capture("settings");

            // Estados secundarios: vista de semana, tablero en lista y una nota abierta en el editor.
            vm.NavigateCommand.Execute(AppPage.Calendar);
            vm.Calendar!.SetViewCommand.Execute(CalendarViewMode.Week);
            Capture("calendar-week");
            vm.Calendar.SetViewCommand.Execute(CalendarViewMode.Month);

            vm.NavigateCommand.Execute(AppPage.Kanban);
            vm.Kanban!.IsListLayout = true;
            Capture("kanban-list");
            vm.Kanban.IsListLayout = false;

            vm.NavigateCommand.Execute(AppPage.Notes);
            var card = System.Linq.Enumerable.FirstOrDefault(vm.Notes!.Notes, n => n.Note.Title == "Bienvenida");
            if (card is not null)
            {
                vm.Notes.OpenNote(card.Note);
                Capture("editor");
            }
        }
        finally
        {
            window?.Close();
            Dispatcher.UIThread.RunJobs();
            ShapeService.Apply(CornerStyle.Square);
            firstInstance.SetValue(null, previous);
            enki.Localization.LocalizationService.Instance.SetLanguage(previousCulture);
        }
    }
}
