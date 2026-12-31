using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;

namespace enki.Views;

/// <summary>Lo común a los desplegables de la franja superior de la mejorada: al abrirse se quedan con el
/// teclado, y Esc los cierra y devuelve el foco a donde estaba.</summary>
public abstract class EnhancedFlyout : UserControl
{
    private IInputElement? _focusBefore;

    protected EnhancedFlyout()
    {
        Focusable = true;
        AddHandler(KeyDownEvent, OnFlyoutKeyDown, RoutingStrategies.Bubble);
    }

    protected abstract void Close();

    /// <summary>Dónde queda el foco al abrir: en el propio desplegable, y el primer Tab entra en él.</summary>
    protected virtual void FocusFirst() => Focus();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // El emergente vive en su propia raíz: el foco de antes se le pregunta a la ventana que lo abre.
        var popup = this.FindLogicalAncestorOfType<Popup>();
        _focusBefore = popup is null ? null : TopLevel.GetTopLevel(popup)?.FocusManager?.GetFocusedElement();
        Dispatcher.UIThread.Post(FocusFirst, DispatcherPriority.Loaded);
    }

    private void OnFlyoutKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.Handled) return;
        e.Handled = true;
        var back = _focusBefore;
        Close();
        if (back is Visual visual && TopLevel.GetTopLevel(visual) is not null) back.Focus(NavigationMethod.Tab);
    }
}
