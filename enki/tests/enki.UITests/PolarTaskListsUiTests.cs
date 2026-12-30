using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;

namespace enki.UITests;

/// <summary>Listas de la gestión de tareas de Polar (<c>.docs/agent-docs/ui-ux-audit.md</c>): comprueba
/// sobre la <see cref="KanbanView"/> real lo que una captura no puede demostrar — nombres accesibles,
/// acciones ocultas en reposo y visibles al recibir el foco, y que cada fila de lista deja todo su ancho
/// al nombre.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class PolarTaskListsUiTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"enki-polar-ui-{Guid.NewGuid():N}");

    public PolarTaskListsUiTests() => HeadlessApp.EnsureInitialized();

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }

    private (KanbanView View, PolarTaskManagementViewModel Management, Window Window) CreateView()
    {
        var settings = new SettingsService(_directory);
        var auth = new PolarAuthService(settings);
        var tasks = new PolarTaskService(_directory);
        var list = tasks.CreateList("compras de la semana", "ic_list", "#7F52FF", false);
        tasks.CreateTask(list, "comprar pan", "integral", 2, null, PolarRecurrence.None, 0, []);
        tasks.SetTaskCompleted(tasks.CreateTask(list, "comprar leche", "", 0, null, PolarRecurrence.None, 0, []), true);

        var sync = new PolarSyncService(auth, new SupabaseRestClient(auth), tasks, new ReminderService(_directory), settings);
        var management = new PolarTaskManagementViewModel(tasks, sync, settings);
        var kanban = new KanbanViewModel(new KanbanService(_directory), auth, management)
        {
            DisplayMode = KanbanDisplayMode.TaskManagement
        };
        management.SetViewModeCommand.Execute("Lists");

        var view = new KanbanView { DataContext = kanban };
        var window = new Window { Content = view, Width = 1320, Height = 820 };
        window.Show();
        window.GetLayoutManager()!.ExecuteLayoutPass();
        // Deja correr KanbanView_Loaded (que toma el foco para los atajos) antes de actuar, como en uso real.
        Dispatcher.UIThread.RunJobs();
        Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        return (view, management, window);
    }

    private static Button TaskRow(KanbanView view, string title) => view.GetVisualDescendants().OfType<Button>()
        .Single(b => b.Classes.Contains("polar-task-row") && b.IsEffectivelyVisible && AutomationProperties.GetName(b) == title);

    [Fact]
    public void TaskRow_IsNamedByItsTitle_AndRevealsItsActionsOnlyWhenFocused()
    {
        var (view, _, window) = CreateView();
        try
        {
            var row = TaskRow(view, "comprar pan");
            var actions = row.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Classes.Contains("card-actions"));
            actions.Transitions = null;
            Assert.Equal(0, actions.Opacity);

            var checkbox = row.GetVisualDescendants().OfType<Button>().First();
            Assert.Equal(enki.Localization.LocalizationService.Instance["Polar_TaskDetail_MarkCompleted"], AutomationProperties.GetName(checkbox));

            checkbox.Focus(NavigationMethod.Tab);
            window.GetLayoutManager()!.ExecuteLayoutPass();
            Assert.Equal(1, actions.Opacity);
            Assert.NotNull(row.ContextMenu);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void ListRow_HasNoPermanentEditButton_AndIsNamedWithItsProgress()
    {
        var (view, management, window) = CreateView();
        try
        {
            var row = view.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("polar-list-item"));
            Assert.Empty(row.GetVisualDescendants().OfType<Button>());
            Assert.Equal(management.Lists[0].AccessibleName, AutomationProperties.GetName(row));
            Assert.NotNull(row.ContextMenu);

            var name = row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("polar-list-name"));
            Assert.True(name.LetterSpacing < 1, "El nombre de la lista no debe heredar el espaciado de los rótulos de navegación.");
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void HomeAndLists_ShareTheSameRow_AndHomeHidesTheListsPanel()
    {
        var (view, management, window) = CreateView();
        try
        {
            management.SetViewModeCommand.Execute("Home");
            window.GetLayoutManager()!.ExecuteLayoutPass();

            var homeRow = TaskRow(view, "comprar pan");
            Assert.NotNull(homeRow.ContextMenu);
            Assert.DoesNotContain(view.GetVisualDescendants().OfType<Button>(),
                b => b.Classes.Contains("polar-list-item") && b.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void ListEditor_FocusesItsNameField_AndEscapeCancelsIt()
    {
        var (view, management, window) = CreateView();
        try
        {
            management.OpenCreateListCommand.Execute(null);
            // El Popup se abre y se mide en el siguiente fotograma; el foco inicial llega después.
            for (var i = 0; i < 3; i++)
            {
                window.GetLayoutManager()!.ExecuteLayoutPass();
                Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
            }

            var host = view.GetLogicalDescendants().OfType<enki.Controls.ModalOverlayHost>()
                .Single(h => h.IsOpen && h.Content is Control { DataContext: PolarListEditorViewModel });
            Assert.NotNull(host.CancelCommand);
            var card = (Control)host.Content!;
            Dispatcher.UIThread.RunJobs();
            var nameField = card.GetVisualDescendants().OfType<TextBox>().First();
            Assert.True(nameField.IsFocused, "Al abrir, el foco debe ir al campo del nombre.");

            card.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
            Assert.Null(management.ListEditor);
        }
        finally
        {
            window.Close();
        }
    }
}
