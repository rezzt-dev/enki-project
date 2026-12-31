using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using enki.Localization;
using enki.ViewModels;

namespace enki.Views;

/// <summary>La shell de la mejorada. Hereda todo el comportamiento de la predeterminada —secciones, panel del
/// asistente, desplazamiento y foco— y cambia el marco: otra barra lateral y la franja superior.</summary>
public sealed class EnhancedShellView : ShellView
{
    /// <summary>Por debajo de este ancho, un panel secundario abierto pliega la barra lateral.</summary>
    private const double SidebarFoldWidth = 1100;

    /// <summary>Paso del ancho del panel con las flechas del teclado.</summary>
    private const double PanelResizeStep = 16;

    private readonly EnhancedTopStrip _strip = new();
    private MainWindowViewModel? _watchedViewModel;
    private NotesViewModel? _watchedNotes;
    private EditorViewModel? _watchedEditor;
    private bool _spacePending;

    public EnhancedShellView()
    {
        var root = (Grid)Content!;
        var sidebarSlot = (Border)root.Children[0];
        var content = (Grid)root.Children[1];
        var sidebar = new EnhancedSidebar();

        // El selector de almacén es el mismo control, con su desplegable.
        var vault = VaultSwitcherRow;
        ((Panel)vault.Parent!).Children.Remove(vault);
        sidebar.VaultHost.Children.Add(vault);
        var trigger = (Button)vault.Children[0];
        trigger.Margin = default;
        // Sin antetítulo: el nombre del almacén basta.
        ((StackPanel)((Grid)trigger.Content!).Children[1]).Children[0].IsVisible = false;

        sidebarSlot.Child = sidebar;
        BrandIcon = sidebar.BrandIcon;
        NavScroll = sidebar.NavScroll;
        DragsWindow(sidebar.BrandRow);

        content.Children[0] = _strip;
        DragsWindow(_strip.DragArea);

        // El botón cambia de sitio al plegar: el foco del teclado se va con él.
        FollowFocus(sidebar.FoldButton, _strip.UnfoldButton);
        FollowFocus(_strip.UnfoldButton, sidebar.FoldButton);

        // Sin textura de grano sobre el contenido.
        foreach (var grain in ((Grid)content.Children[1]).Children.OfType<Border>().ToList()) grain.IsVisible = false;

        SetUpPanelGrip(this.FindControl<Panel>("AssistantPanelGrip")!);
        DataContextChanged += (_, _) => Watch(DataContext as MainWindowViewModel);
        SizeChanged += (_, _) => QueueSpaceCheck();
    }

    public override ShellScroll Release()
    {
        Watch(null);
        return base.Release();
    }

    // ===================== Plegado de la barra por falta de sitio =====================

    private void Watch(MainWindowViewModel? viewModel)
    {
        if (ReferenceEquals(viewModel, _watchedViewModel)) return;
        if (_watchedViewModel is not null)
        {
            _watchedViewModel.PropertyChanged -= OnWatchedChanged;
            // La shell que venga detrás decide por su cuenta.
            _watchedViewModel.SetSidebarSpaceConstrained(false);
        }
        _watchedViewModel = viewModel;
        if (viewModel is not null) viewModel.PropertyChanged += OnWatchedChanged;
        WatchEditor();
        QueueSpaceCheck();
    }

    // Las notas y la pestaña elegida cambian: se sigue siempre a las de ahora.
    private void WatchEditor()
    {
        var notes = _watchedViewModel?.Notes;
        if (!ReferenceEquals(notes, _watchedNotes))
        {
            if (_watchedNotes is not null) _watchedNotes.PropertyChanged -= OnWatchedChanged;
            _watchedNotes = notes;
            if (notes is not null) notes.PropertyChanged += OnWatchedChanged;
        }
        var editor = notes?.ActiveEditor;
        if (ReferenceEquals(editor, _watchedEditor)) return;
        if (_watchedEditor is not null) _watchedEditor.PropertyChanged -= OnWatchedChanged;
        _watchedEditor = editor;
        if (editor is not null) editor.PropertyChanged += OnWatchedChanged;
    }

    private void OnWatchedChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.CurrentPage) or nameof(NotesViewModel.ActiveEditor))
            WatchEditor();
        else if (e.PropertyName is not (nameof(MainWindowViewModel.IsAssistantPanelVisible)
                 or nameof(MainWindowViewModel.IsZenMode) or nameof(EditorViewModel.IsSidePanelVisible)
                 or nameof(EditorViewModel.IsSimplifiedView)))
            return;
        QueueSpaceCheck();
    }

    // Aplazado: el panel del editor cambia a veces durante el propio cálculo de tamaños.
    private void QueueSpaceCheck()
    {
        if (_spacePending) return;
        _spacePending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _spacePending = false;
            if (_watchedViewModel is not { } vm || Bounds.Width <= 0) return;
            var panelOpen = vm.IsAssistantPanelVisible
                            || vm.CurrentPage is NotesViewModel && !vm.IsZenMode
                            && _watchedEditor is { IsSidePanelVisible: true, IsSimplifiedView: false };
            vm.SetSidebarSpaceConstrained(panelOpen && Bounds.Width < SidebarFoldWidth);
        }, DispatcherPriority.Loaded);
    }

    // ===================== Tirador del panel del asistente =====================

    /// <summary>La línea del tirador solo se ve con el puntero, el foco o al arrastrar; con el foco, las flechas
    /// hacen lo mismo que arrastrar.</summary>
    private void SetUpPanelGrip(Panel grip)
    {
        grip.Classes.Add("panel-grip");
        grip.Focusable = true;
        grip.Children.Add(new Border { Classes = { "panel-grip-line" }, IsHitTestVisible = false });
        grip.Bind(AutomationProperties.NameProperty, (BindingBase)new TrExtension("Shell_ResizePanel").ProvideValue(null!));
        grip.AddHandler(PointerPressedEvent, (_, _) => grip.Classes.Set("dragging", true), handledEventsToo: true);
        grip.AddHandler(PointerReleasedEvent, (_, _) => grip.Classes.Set("dragging", false), handledEventsToo: true);
        grip.PointerCaptureLost += (_, _) => grip.Classes.Set("dragging", false);
        grip.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Left or Key.Right) || DataContext is not MainWindowViewModel vm) return;
            vm.AssistantPanelWidth += e.Key == Key.Left ? PanelResizeStep : -PanelResizeStep;
            vm.PersistAssistantPanelWidth();
            e.Handled = true;
        };
    }

    private static void FollowFocus(Button from, Button to) => from.Click += (_, _) =>
    {
        if (!from.Classes.Contains(":focus-visible")) return;
        Dispatcher.UIThread.Post(() => to.Focus(NavigationMethod.Tab));
    };

    public override Control? SearchAnchor => _strip.CommandSlot;

    public override void ReserveTitleActions(double width) => _strip.Padding = new Thickness(0, 0, width, 0);
}
