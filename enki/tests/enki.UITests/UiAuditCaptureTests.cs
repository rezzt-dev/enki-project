using System;
using System.IO;
using System.Reflection;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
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
/// <c>ENKI_UI_AUDIT_LANG</c> elige el idioma (<c>es-ES</c> si no está) y <c>ENKI_UI_AUDIT_SHAPE=Rounded</c> la
/// forma redondeada. <c>ENKI_UI_AUDIT_PASS=sections|states|frame</c> captura solo una parte y
/// <c>ENKI_UI_AUDIT_ONLY=dark-980x620</c> una sola configuración, para repartirlas en procesos paralelos.
/// <c>ENKI_UI_AUDIT_DESIGN=Enhanced</c> captura la interfaz mejorada y
/// <c>ENKI_UI_AUDIT_CUSTOM_THEME=high-contrast-dark</c> un tema integrado o de alto contraste.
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

    internal sealed class UiContext : IDisposable
    {
        private readonly SynchronizationContext? _original = SynchronizationContext.Current;
        public UiContext() => SynchronizationContext.SetSynchronizationContext(new AvaloniaSynchronizationContext());
        public void Dispose() => SynchronizationContext.SetSynchronizationContext(_original);
    }

    private static string AuditLanguage =>
        Environment.GetEnvironmentVariable("ENKI_UI_AUDIT_LANG") is { Length: > 0 } code ? code : "es-ES";

    private static bool IsSkipped(string theme, int width, int height) =>
        Environment.GetEnvironmentVariable("ENKI_UI_AUDIT_ONLY") is { Length: > 0 } only &&
        only != $"{theme}-{width}x{height}";

    /// <summary>La aplicación fija la variante al arrancar (<c>App.ApplyStoredThemeVariant</c>) y el arnés no
    /// pasa por ahí: sin esto, el arranque y el primer uso saldrían con la variante por defecto.</summary>
    private sealed class ThemeScope : IDisposable
    {
        private readonly ThemeVariant? _previous = Application.Current!.RequestedThemeVariant;
        public ThemeScope(string theme) =>
            Application.Current!.RequestedThemeVariant = theme == "light" ? ThemeVariant.Light : ThemeVariant.Dark;
        public void Dispose() => Application.Current!.RequestedThemeVariant = _previous;
    }

    internal static void Spin(int milliseconds)
    {
        var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < until)
        {
            Thread.Sleep(20);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    internal static void SeedVault(string vault)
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

    /// <summary>Segunda pasada: vistas de árbol, secciones con datos, formularios, confirmaciones y todas las
    /// subsecciones de Ajustes. Usa las mismas órdenes que la interfaz.</summary>
    private static void CaptureDialogsAndData(MainWindowViewModel vm, Action<string> capture)
    {
        vm.NavigateCommand.Execute(AppPage.Files);
        vm.Files!.ShowTreeViewCommand.Execute(null);
        capture("files-tree");
        vm.Files.ShowBrowserViewCommand.Execute(null);

        vm.NavigateCommand.Execute(AppPage.Skills);
        vm.Skills!.ShowTreeViewCommand.Execute(null);
        capture("skills-tree");
        vm.Skills.ShowBrowserViewCommand.Execute(null);

        vm.NavigateCommand.Execute(AppPage.Calendar);
        vm.Calendar!.SetViewCommand.Execute(CalendarViewMode.Day);
        capture("calendar-day");
        vm.Calendar.SetViewCommand.Execute(CalendarViewMode.Agenda);
        capture("calendar-agenda");
        vm.Calendar.SetViewCommand.Execute(CalendarViewMode.Month);
        vm.Calendar.OpenQuickCreateForReferenceDateCommand.Execute(null);
        capture("calendar-create");
        vm.Calendar.CancelQuickCreateCommand.Execute(null);

        vm.NavigateCommand.Execute(AppPage.Kanban);
        var column = vm.Kanban!.Columns[0];
        vm.Kanban.OpenCardDetailCommand.Execute(column.Cards[0]);
        capture("kanban-detail");
        vm.Kanban.CloseCardDetailCommand.Execute(null);
        vm.Kanban.OpenEditCardCommand.Execute(column.Cards[0]);
        capture("kanban-edit");
        vm.Kanban.CancelCardEditorCommand.Execute(null);
        vm.Kanban.RequestDeleteCardCommand.Execute(column.Cards[0]);
        capture("kanban-delete");
        vm.Kanban.CancelDeleteCardCommand.Execute(null);

        vm.NavigateCommand.Execute(AppPage.Reminders);
        vm.Reminders!.OpenCreateEditorCommand.Execute(null);
        capture("reminder-create");
        vm.Reminders.Editor!.Title = "Enviar el informe trimestral";
        vm.Reminders.SaveEditorCommand.Execute(null);
        capture("reminders-data");
        vm.Reminders.RequestClearAllCommand.Execute(null);
        capture("reminders-clear");
        vm.Reminders.CancelClearAllCommand.Execute(null);

        vm.NavigateCommand.Execute(AppPage.Habits);
        vm.Habits!.NewHabitCommand.Execute(null);
        vm.Habits.Editor!.Name = "Leer veinte páginas";
        capture("habit-create");
        vm.Habits.SaveEditorCommand.Execute(null);
        capture("habits-data");
        vm.Habits.RequestArchiveHabitCommand.Execute(vm.Habits.Habits[0]);
        capture("habit-archive");
        vm.Habits.CancelArchiveHabitCommand.Execute(null);

        vm.NavigateCommand.Execute(AppPage.TagManager);
        vm.TagManager!.RequestDeleteCommand.Execute(vm.TagManager.Items[0]);
        capture("tag-delete");
        vm.TagManager.CancelDeleteCommand.Execute(null);

        vm.NavigateCommand.Execute(AppPage.Notes);
        var note = System.Linq.Enumerable.First(vm.Notes!.Notes, n => n.Note.Title == "Bienvenida");
        vm.Notes.RequestDeleteNoteCommand.Execute(note);
        capture("note-delete");
        vm.Notes.ConfirmDeleteNoteCommand.Execute(null);
        vm.NavigateCommand.Execute(AppPage.Trash);
        capture("trash-data");
        vm.Trash!.RequestEmptyTrashCommand.Execute(null);
        capture("trash-empty-confirm");
        vm.Trash.CancelEmptyCommand.Execute(null);
        vm.NavigateCommand.Execute(AppPage.Notifications);
        capture("notifications-data");

        vm.NavigateCommand.Execute(AppPage.Dashboard);
        vm.OpenGlobalSearch();
        capture("global-search");
        vm.CloseGlobalSearch();
        vm.OpenCommandPalette();
        capture("command-palette");
        vm.CommandPalette.IsOpen = false;

        vm.OpenSettingsCommand.Execute(null);
        foreach (var section in Enum.GetValues<SettingsSection>())
        {
            vm.Settings!.SelectSectionCommand.Execute(section);
            capture("settings-" + section.ToString().ToLowerInvariant());
        }
    }

    /// <summary>Tercera pasada: el marco (barra plegada, emergentes de la franja superior, panel del asistente),
    /// los modos del editor y la ventana de captura rápida.</summary>
    private static void CaptureFrameStates(MainWindowViewModel vm, MainWindow window, Action<string> capture,
        Action<Window, string> captureWindow)
    {
        vm.NavigateCommand.Execute(AppPage.Dashboard);
        vm.ToggleSidebarCommand.Execute(null);
        capture("frame-sidebar-collapsed");
        vm.ToggleSidebarCommand.Execute(null);

        vm.NotificationCenter.IsOpen = true;
        capture("frame-popup-notifications");
        vm.NotificationCenter.IsOpen = false;
        vm.ReminderInbox.IsOpen = true;
        capture("frame-popup-reminders");
        vm.ReminderInbox.IsOpen = false;
        vm.QuickCapture.ToggleCommand.Execute(null);
        capture("frame-popup-inbox");
        vm.QuickCapture.ToggleCommand.Execute(null);
        vm.OpenQuickSwitcher();
        capture("frame-popup-quick-switcher");
        vm.QuickSwitcher.IsOpen = false;
        vm.WebClip.Open();
        capture("frame-popup-web-clip");
        vm.WebClip.IsOpen = false;
        vm.VaultSwitcher.IsOpen = true;
        capture("frame-popup-vault-switcher");
        vm.VaultSwitcher.IsOpen = false;

        vm.NavigateCommand.Execute(AppPage.Notes);
        var note = System.Linq.Enumerable.First(vm.Notes!.Notes, n => n.Note.Title == "Bienvenida");
        vm.Notes.OpenNote(note.Note);
        var editor = vm.Notes.ActiveEditor!;
        editor.ToggleSourceModeCommand.Execute(null);
        capture("frame-editor-source");
        editor.ToggleSourceModeCommand.Execute(null);
        editor.ToggleReadingModeCommand.Execute(null);
        capture("frame-editor-reading");
        editor.ToggleReadingModeCommand.Execute(null);
        // El modo zen es una preferencia estática compartida: se deja como estaba.
        editor.ToggleZenModeCommand.Execute(null);
        capture("frame-editor-zen");
        editor.ToggleZenModeCommand.Execute(null);
        // Plegado en ancho y desplegado en estrecho: el panel lateral en el estado contrario al de partida.
        editor.ToggleSidePanelCommand.Execute(null);
        capture("frame-editor-side-panel-toggled");
        editor.ToggleSidePanelCommand.Execute(null);
        vm.ToggleAssistantPanelCommand.Execute(null);
        capture("frame-editor-assistant-panel");
        vm.ToggleAssistantPanelCommand.Execute(null);
        vm.Notes.ShowBrowsingModeCommand.Execute(null);

        window.ShowQuickCapture();
        var quick = (QuickCaptureWindow)typeof(MainWindow)
            .GetField("_quickCaptureWindow", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
        vm.QuickCapture.Draft = "Llamar a Ana mañana a las 10 #trabajo";
        captureWindow(quick, "frame-quick-capture-window");
        quick.Close();
        vm.QuickCapture.Draft = string.Empty;
    }

    /// <summary>Primer arranque: elección de idioma y, con idioma pero sin almacén, elección de carpeta.</summary>
    [Theory]
    [InlineData("dark", 980, 620)]
    [InlineData("light", 980, 620)]
    [InlineData("dark", 1320, 820)]
    [InlineData("light", 1320, 820)]
    public void CaptureFirstRun(string theme, int width, int height)
    {
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is not { Length: > 0 } output) return;
        if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is null || IsSkipped(theme, width, height)) return;
        Directory.CreateDirectory(output);

        using var profile = new IsolatedUserProfile(_directory);
        using var context = new UiContext();
        using var variant = new ThemeScope(theme);
        var firstInstance = typeof(SingleInstanceGuard).GetProperty(nameof(SingleInstanceGuard.IsFirstInstance))!;
        var previous = SingleInstanceGuard.IsFirstInstance;
        var previousCulture = enki.Localization.LocalizationService.Instance.CurrentCulture.Name;
        try
        {
            firstInstance.SetValue(null, true);
            enki.Localization.LocalizationService.Instance.SetLanguage(AuditLanguage);
            foreach (var (name, language) in new[] { ("first-run-language", ""), ("first-run-vault", AuditLanguage) })
            {
                var settings = new SettingsService(Path.Combine(_directory, name));
                settings.Settings.Language = language;
                settings.Settings.Theme = theme == "light" ? "Light" : "Dark";
                settings.Settings.UseSubtleAnimations = true;
                settings.Save();

                var window = new MainWindow(settings) { Width = width, Height = height };
                try
                {
                    window.Show();
                    var overlay = window.FindControl<StartupScreen>("StartupOverlay")!;
                    var deadline = DateTime.UtcNow.AddSeconds(8);
                    Spin(300);
                    while ((overlay.IsVisible || window.DataContext is null) && DateTime.UtcNow < deadline) Spin(100);
                    Spin(500);
                    window.UpdateLayout();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    using var frame = window.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(output, $"{theme}-{width}x{height}-{name}.png"), PngBitmapEncoderOptions.Default);
                }
                finally
                {
                    window.Close();
                    Dispatcher.UIThread.RunJobs();
                }
            }
        }
        finally
        {
            firstInstance.SetValue(null, previous);
            enki.Localization.LocalizationService.Instance.SetLanguage(previousCulture);
        }
    }

    [Theory]
    [InlineData("light", 980, 620)]
    [InlineData("dark", 1320, 820)]
    [InlineData("light", 1320, 820)]
    [InlineData("dark", 980, 620)]
    [InlineData("dark", 1920, 1080)]
    public void CaptureEverySection(string theme, int width, int height)
    {
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is not { Length: > 0 } output) return;
        if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is null || IsSkipped(theme, width, height)) return;
        Directory.CreateDirectory(output);

        using var profile = new IsolatedUserProfile(_directory);
        using var context = new UiContext();
        using var variant = new ThemeScope(theme);
        var firstInstance = typeof(SingleInstanceGuard).GetProperty(nameof(SingleInstanceGuard.IsFirstInstance))!;
        var previous = SingleInstanceGuard.IsFirstInstance;
        var previousCulture = enki.Localization.LocalizationService.Instance.CurrentCulture.Name;
        MainWindow? window = null;
        try
        {
            firstInstance.SetValue(null, true);
            enki.Localization.LocalizationService.Instance.SetLanguage(AuditLanguage);
            var settings = new SettingsService(_directory);
            settings.Settings.Language = AuditLanguage;
            settings.Settings.Theme = theme == "light" ? "Light" : "Dark";
            settings.Settings.UseSubtleAnimations = true;
            // ENKI_UI_AUDIT_SHAPE=Rounded captura el modo Redondeado; sin ella, el Cuadrado de siempre.
            settings.Settings.InterfaceCornerStyle = Environment.GetEnvironmentVariable("ENKI_UI_AUDIT_SHAPE") ?? "Square";
            ShapeService.Apply(ShapeService.Parse(settings.Settings.InterfaceCornerStyle));
            settings.Settings.InterfaceDesign = Environment.GetEnvironmentVariable("ENKI_UI_AUDIT_DESIGN") ?? "Default";
            InterfaceDesignService.Apply(InterfaceDesignService.Parse(settings.Settings.InterfaceDesign));
            settings.Settings.ActiveCustomThemeId = Environment.GetEnvironmentVariable("ENKI_UI_AUDIT_CUSTOM_THEME");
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

            // ENKI_UI_AUDIT_PASS=sections|states|frame captura solo una parte, para repartirlas en procesos paralelos.
            var pass = Environment.GetEnvironmentVariable("ENKI_UI_AUDIT_PASS");
            void Capture(string name)
            {
                Spin(250);
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(output, $"{theme}-{width}x{height}-{name}.png"), PngBitmapEncoderOptions.Default);
            }

            void CaptureWindow(Window target, string name)
            {
                Spin(250);
                target.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                using var frame = target.CaptureRenderedFrame();
                frame?.Save(Path.Combine(output, $"{theme}-{width}x{height}-{name}.png"), PngBitmapEncoderOptions.Default);
            }

            if (pass == "states")
            {
                CaptureDialogsAndData(vm, Capture);
                return;
            }
            if (pass == "frame")
            {
                CaptureFrameStates(vm, window, Capture, CaptureWindow);
                return;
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
                vm.Notes.ShowBrowsingModeCommand.Execute(null);
            }
            if (pass is null)
            {
                // Antes que la segunda pasada: esta deja Ajustes abierto y borra la nota de ejemplo.
                CaptureFrameStates(vm, window, Capture, CaptureWindow);
                CaptureDialogsAndData(vm, Capture);
            }
        }
        finally
        {
            window?.Close();
            Dispatcher.UIThread.RunJobs();
            ShapeService.Apply(CornerStyle.Square);
            InterfaceDesignService.Apply(InterfaceDesign.Default);
            firstInstance.SetValue(null, previous);
            enki.Localization.LocalizationService.Instance.SetLanguage(previousCulture);
        }
    }
}
