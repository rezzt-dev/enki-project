using System;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;

namespace enki.UITests;

/// <summary>Arnés de capturas de las listas de la gestión de tareas de Polar
/// (<c>.docs/agent-docs/ui-ux-audit.md</c>, bloque «Gestión de tareas · listas»). Monta la
/// <see cref="KanbanView"/> real en modo <see cref="KanbanDisplayMode.TaskManagement"/> con datos de Polar
/// desechables —nombres largos, tareas vencidas, subtareas, una lista en cadena, una lista terminada y otra
/// vacía— y guarda una captura de cada estado y diálogo en tema oscuro y claro, al tamaño de diseño y al
/// mínimo de la ventana.
///
/// Igual que <see cref="UiAuditCaptureTests"/>, solo actúa con <c>ENKI_UI_AUDIT=&lt;carpeta&gt;</c> y
/// <c>ENKI_GRAPH_PREVIEW</c> definidas (Skia real); sin ellas termina sin hacer nada. Los datos viven en
/// una carpeta temporal propia.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class PolarTaskListsCaptureTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"enki-polar-audit-{Guid.NewGuid():N}");

    public PolarTaskListsCaptureTests() => HeadlessApp.EnsureInitialized();

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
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

    private static void Seed(PolarTaskService tasks)
    {
        var none = Array.Empty<string>();
        var main = tasks.CreateList("main · to do list con un nombre bastante largo", "ic_folder", "#7F52FF", false);
        var overdue = tasks.CreateTask(main, "alquilar pabellón aldea", "decirle a antonio que si se podría alquilar el pabellón de 5 a 6",
            3, DateTime.UtcNow.AddDays(-1), PolarRecurrence.None, 0, ["cumple"]);
        var kitchen = tasks.CreateTask(main, "pueblo | preparar cosas de cocina",
            "preparar las cosas indicadas para llevar al pueblo durante el cumpleaños y el puente.",
            1, DateTime.UtcNow.AddDays(2), PolarRecurrence.Weekly, 45, ["pueblo"]);
        foreach (var title in new[] { "sartenes", "cubiertos", "manteles" }) tasks.AddSubtask(kitchen, title);
        tasks.SetSubtaskCompleted(tasks.Store.Subtasks.First(s => s.TaskId == kitchen.Id), true);
        tasks.CreateTask(main, "una tarea con un título especialmente largo para comprobar cómo se ajusta en varias líneas dentro de la fila sin romper la alineación de las acciones",
            "", 2, null, PolarRecurrence.None, 0, none);
        tasks.CreateTask(main, "sin descripción ni metadatos", "", 0, null, PolarRecurrence.None, 0, none);
        for (var i = 1; i <= 4; i++)
            tasks.SetTaskCompleted(tasks.CreateTask(main, $"tarea terminada {i}", "", 0, null, PolarRecurrence.None, 0, none), true);
        _ = overdue;

        var chain = tasks.CreateList("proyectos · despliegue", "ic_list", "#7F52FF", true);
        tasks.CreateTask(chain, "preparar el entorno", "", 0, null, PolarRecurrence.None, 0, none);
        tasks.CreateTask(chain, "publicar la versión", "", 0, null, PolarRecurrence.None, 0, none);

        var done = tasks.CreateList("house · to do", "ic_home", "#7F52FF", false);
        tasks.SetTaskCompleted(tasks.CreateTask(done, "limpiar la terraza", "", 0, null, PolarRecurrence.None, 0, none), true);

        tasks.CreateList("cook", "ic_list", "#7F52FF", false);
    }

    [Theory]
    [InlineData("dark", 1320, 820)]
    [InlineData("light", 1320, 820)]
    [InlineData("dark", 980, 620)]
    public void CaptureEveryListState(string theme, int width, int height)
    {
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is not { Length: > 0 } output) return;
        if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is null) return;
        Directory.CreateDirectory(output);

        var previousTheme = Application.Current!.RequestedThemeVariant ?? Application.Current.ActualThemeVariant;
        var previousCulture = enki.Localization.LocalizationService.Instance.CurrentCulture.Name;
        Window? window = null;
        try
        {
            enki.Localization.LocalizationService.Instance.SetLanguage("es-ES");
            Application.Current.RequestedThemeVariant = theme == "light" ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;

            var settings = new SettingsService(_directory);
            var auth = new PolarAuthService(settings);
            var tasks = new PolarTaskService(_directory);
            Seed(tasks);
            var sync = new PolarSyncService(auth, new SupabaseRestClient(auth), tasks, new ReminderService(_directory), settings);
            var management = new PolarTaskManagementViewModel(tasks, sync, settings);
            var kanban = new KanbanViewModel(new KanbanService(_directory), auth, management)
            {
                DisplayMode = KanbanDisplayMode.TaskManagement
            };
            var view = new KanbanView { DataContext = kanban };
            window = new Window { Content = view, Width = width, Height = height };
            window.Show();

            var prefix = $"polar-{theme}-{width}x{height}";
            void Capture(string name)
            {
                Spin(400);
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(output, $"{prefix}-{name}.png"), PngBitmapEncoderOptions.Default);
            }

            // Los modales viven en un Popup fuera del árbol del tablero: se saca su tarjeta a la ventana
            // para fotografiarla sola, igual que hacen las pruebas de ModalOverlayHost.
            void CaptureModal(string name, Func<object?, bool> matches)
            {
                Spin(100);
                var host = view.GetLogicalDescendants().OfType<enki.Controls.ModalOverlayHost>()
                    .First(h => h.IsOpen && h.Content is Control c && matches(c.DataContext));
                var card = (Control)host.Content!;
                var dataContext = card.DataContext;
                host.Content = null;
                window.Content = new Border
                {
                    Background = window.FindResource("AppBackgroundBrush") as Avalonia.Media.IBrush ?? Avalonia.Media.Brushes.Black,
                    Child = card
                };
                card.DataContext = dataContext;
                Capture(name);
                ((Border)window.Content).Child = null;
                window.Content = view;
                host.Content = card;
            }

            management.SetViewModeCommand.Execute("Lists");
            Capture("lists");

            management.ToggleCompletedSectionCommand.Execute(null);
            Capture("lists-completed-expanded");
            management.ToggleCompletedSectionCommand.Execute(null);

            management.SelectListCommand.Execute(management.Lists.First(l => l.IsDependencyChain));
            Capture("lists-chain");

            management.SelectListCommand.Execute(management.Lists.First(l => l.IsFullyDone));
            Capture("lists-all-done");

            management.SelectListCommand.Execute(management.Lists.First(l => l.TaskCount == 0));
            Capture("lists-empty-list");

            management.ShowTagFilter = true;
            management.SelectListCommand.Execute(management.Lists[0]);
            Capture("lists-tags");
            management.ShowTagFilter = false;

            management.SetViewModeCommand.Execute("Home");
            Capture("home");

            management.SetViewModeCommand.Execute("Lists");
            management.SelectListCommand.Execute(management.Lists[0]);

            management.OpenEditListCommand.Execute(management.Lists[0]);
            CaptureModal("modal-list-editor", dc => dc is PolarListEditorViewModel);
            management.CancelListEditorCommand.Execute(null);

            management.RequestDeleteListCommand.Execute(management.Lists[0]);
            CaptureModal("modal-list-delete", dc => dc is PolarTaskListItemViewModel);
            management.CancelDeleteListCommand.Execute(null);

            var row = management.PendingTaskRows[1];
            management.OpenTaskDetailCommand.Execute(row);
            CaptureModal("modal-task-detail", dc => dc is PolarTaskDetailViewModel);
            management.CloseTaskDetailCommand.Execute(null);

            management.RequestDeleteTaskCommand.Execute(management.PendingTaskRows[0]);
            CaptureModal("modal-task-delete", dc => dc is PolarTaskRowViewModel);
            management.CancelDeleteTaskCommand.Execute(null);

            // Sin listas: se borran todas para ver el estado vacío inicial.
            foreach (var list in tasks.Store.Lists.Where(l => !l.IsDeleted).ToList()) tasks.DeleteList(list);
            management.Reload();
            Capture("lists-no-lists");
            management.SetViewModeCommand.Execute("Home");
            Capture("home-empty");
        }
        finally
        {
            window?.Close();
            Dispatcher.UIThread.RunJobs();
            Application.Current.RequestedThemeVariant = previousTheme;
            enki.Localization.LocalizationService.Instance.SetLanguage(previousCulture);
        }
    }
}
