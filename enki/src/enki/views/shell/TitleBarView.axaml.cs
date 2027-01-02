using System;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Los botones que la ventana superpone arriba a la derecha —buscar, avisos, recordatorios, captura,
/// asistente y botones de ventana— y los emergentes anclados a ellos (ver <c>TitleBarView.axaml</c>). La
/// ventana lo crea de nuevo al cambiar de diseño, igual que la shell.</summary>
public partial class TitleBarView : UserControl
{
    public TitleBarView()
    {
        InitializeComponent();
        // Cambia con los avisos activados y con la barra de título del sistema.
        TitleActions.SizeChanged += (_, _) => OccupiedWidthChanged?.Invoke();
    }

    /// <summary>Lo que la shell tiene que dejar libre a su derecha.</summary>
    public double OccupiedWidth => TitleActions.Bounds.Width + TitleActions.Margin.Right;

    public event Action? OccupiedWidthChanged;

    /// <summary>La paleta se abre bajo el control que ofrezca la shell y, si no ofrece ninguno, bajo la
    /// lupa.</summary>
    public virtual void AnchorSearch(Control? anchor)
    {
        CommandPalettePopup.PlacementTarget = anchor ?? GlobalSearchTrigger;
        CommandPalettePopup.Placement = anchor is null ? PlacementMode.BottomEdgeAlignedRight : PlacementMode.Bottom;
    }

    public void ShowMaximized(bool maximized)
    {
        MaximizeGlyph.IsVisible = !maximized;
        RestoreGlyph.IsVisible = maximized;
    }

    private Window? HostWindow => TopLevel.GetTopLevel(this) as Window;

    private void Minimize_Click(object? sender, RoutedEventArgs e)
    {
        if (HostWindow is { } window) window.WindowState = WindowState.Minimized;
    }

    private void MaximizeRestore_Click(object? sender, RoutedEventArgs e)
    {
        if (HostWindow is { } window)
            window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => HostWindow?.Close();

    /// <summary>Focuses the search box as soon as the global search popup opens, so the user can start
    /// typing immediately without an extra click. The popup is already in the visual tree at this point,
    /// so we search by type rather than relying on a window-level name registration.</summary>
    private void GlobalSearchPopup_Opened(object? sender, EventArgs e)
    {
        if (sender is not Popup popup) return;
        var textBox = popup.FindDescendantOfType<TextBox>();
        textBox?.Focus();
        textBox?.SelectAll();
    }

    private void QuickSwitcherPopup_Opened(object? sender, EventArgs e)
    {
        if (sender is not Popup popup) return;
        // El contenido de un desplegable no cuelga de él en el árbol visual: hay que buscarlo desde Child.
        var textBox = popup.Child?.FindDescendantOfType<TextBox>();
        textBox?.Focus();
        textBox?.SelectAll();
    }

    private void CommandPalettePopup_Opened(object? sender, EventArgs e)
    {
        if (sender is not Popup popup) return;
        var textBox = popup.FindDescendantOfType<TextBox>();
        textBox?.Focus();
        textBox?.SelectAll();
    }

    /// <summary>Foco directo en el borrador al abrir la bandeja de entrada: el gesto es "apunto esto
    /// antes de que se me olvide", así que teclear tiene que funcionar sin un click extra. No hace
    /// SelectAll como el resto de popups de búsqueda — aquí el texto previo es un borrador que se sigue
    /// escribiendo, no una consulta que se reemplaza.</summary>
    private void InboxPopup_Opened(object? sender, EventArgs e)
    {
        if (sender is not Popup popup) return;
        var textBox = popup.FindDescendantOfType<TextBox>();
        textBox?.Focus();
        if (textBox is not null) textBox.CaretIndex = textBox.Text?.Length ?? 0;
    }

    private void WebClipPopup_Opened(object? sender, EventArgs e)
    {
        if (sender is not Popup popup) return;
        var textBox = popup.FindDescendantOfType<TextBox>();
        textBox?.Focus();
        textBox?.SelectAll();
    }

    /// <summary>Enter guarda la página y Escape cierra el popup (o cancela la captura en curso, ver
    /// <c>WebClipViewModel.Cancel</c>) — el web clipper es un solo campo, así que no necesita las flechas
    /// de los otros tres popups del shell.</summary>
    private void WebClipTextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;

        switch (e.Key)
        {
            case Key.Enter:
                e.Handled = true;
                if (vm.WebClip.SaveCommand.CanExecute(null)) vm.WebClip.SaveCommand.Execute(null);
                break;
            case Key.Escape:
                e.Handled = true;
                vm.WebClip.CancelCommand.Execute(null);
                break;
        }
    }

    /// <summary>Atajos de teclado dentro del buscador rápido: flechas para mover la selección,
    /// Enter para abrir la nota seleccionada, Escape la cierra.</summary>
    private void QuickSwitcherTextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox) return;
        if (DataContext is not MainWindowViewModel vm) return;

        switch (e.Key)
        {
            case Key.Down:
                e.Handled = true;
                vm.QuickSwitcher.MoveSelectionDownCommand.Execute(null);
                break;
            case Key.Up:
                e.Handled = true;
                vm.QuickSwitcher.MoveSelectionUpCommand.Execute(null);
                break;
            case Key.Enter:
                e.Handled = true;
                vm.QuickSwitcher.OpenSelectedCommand.Execute(null);
                break;
            case Key.Escape:
                e.Handled = true;
                vm.QuickSwitcher.IsOpen = false;
                break;
        }
    }

    /// <summary>Mismos atajos que <see cref="QuickSwitcherTextBox_KeyDown"/> para la paleta de comandos
    /// (propuesta 25, docs/propuesta-nuevas-funcionalidades.md): flechas mueven la selección, Enter ejecuta
    /// el comando seleccionado, Escape cierra el popup sin ejecutar nada.</summary>
    private void CommandPaletteTextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox) return;
        if (DataContext is not MainWindowViewModel vm) return;

        switch (e.Key)
        {
            case Key.Down:
                e.Handled = true;
                vm.CommandPalette.MoveSelectionDownCommand.Execute(null);
                break;
            case Key.Up:
                e.Handled = true;
                vm.CommandPalette.MoveSelectionUpCommand.Execute(null);
                break;
            case Key.Enter:
                e.Handled = true;
                vm.CommandPalette.OpenSelectedCommand.Execute(null);
                break;
            case Key.Escape:
                e.Handled = true;
                vm.CommandPalette.IsOpen = false;
                break;
        }
    }
}
