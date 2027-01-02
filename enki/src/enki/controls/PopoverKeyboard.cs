using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace enki.Controls;

/// <summary>Comportamiento de teclado de los popovers (<c>Popup</c> + <c>Border.dropdown-popover</c>): Escape
/// cierra el popover y devuelve el foco al botón que lo abrió (<see cref="Popup.PlacementTarget"/>), para que
/// el recorrido con teclado siga donde estaba. Se activa con <c>controls:PopoverKeyboard.CloseOnEscape="True"</c>;
/// cerrar pone <see cref="Popup.IsOpen"/> a falso, así que un enlace TwoWay avisa también al viewmodel.</summary>
public static class PopoverKeyboard
{
    public static readonly AttachedProperty<bool> CloseOnEscapeProperty =
        AvaloniaProperty.RegisterAttached<Popup, bool>("CloseOnEscape", typeof(PopoverKeyboard));

    static PopoverKeyboard()
    {
        CloseOnEscapeProperty.Changed.AddClassHandler<Popup>((popup, change) =>
        {
            popup.Opened -= OnOpened;
            if (change.NewValue is true) popup.Opened += OnOpened;
        });
    }

    public static bool GetCloseOnEscape(Popup popup) => popup.GetValue(CloseOnEscapeProperty);

    public static void SetCloseOnEscape(Popup popup, bool value) => popup.SetValue(CloseOnEscapeProperty, value);

    /// <summary>Al abrirse, el foco pasa al contenido: sin eso Escape no le llega y el teclado se queda detrás, en
    /// el botón que lo abrió. Prefiere el cuadro de búsqueda, si lo hay.</summary>
    public static readonly AttachedProperty<bool> FocusContentProperty =
        AvaloniaProperty.RegisterAttached<Popup, bool>("FocusContent", typeof(PopoverKeyboard));

    public static bool GetFocusContent(Popup popup) => popup.GetValue(FocusContentProperty);

    public static void SetFocusContent(Popup popup, bool value) => popup.SetValue(FocusContentProperty, value);

    private static void FocusFirst(Popup popup)
    {
        if (!popup.IsOpen || popup.Child is not { } content) return;
        var targets = content.GetSelfAndVisualDescendants().OfType<InputElement>()
            .Where(element => element.Focusable && element.IsEffectivelyVisible && element.IsEffectivelyEnabled)
            .ToList();
        var target = targets.OfType<TextBox>().FirstOrDefault() ?? targets.FirstOrDefault();
        // Una lista vacía no tiene nada enfocable: el foco entra en el propio panel, o Escape no llegaría.
        if (target is null && content is InputElement panel)
        {
            panel.Focusable = true;
            target = panel;
        }
        // El anillo solo si se abrió con el teclado: con el ratón, el foco entra sin marcarse.
        var byKeyboard = popup.PlacementTarget?.Classes.Contains(":focus-visible") == true;
        target?.Focus(byKeyboard ? NavigationMethod.Tab : NavigationMethod.Unspecified);
    }

    private static void OnOpened(object? sender, EventArgs e)
    {
        // El contenido vive en su propia raíz de entrada: el manejador va en él y no en el Popup.
        if (sender is not Popup { Child: { } child }) return;
        child.RemoveHandler(InputElement.KeyDownEvent, OnChildKeyDown);
        child.AddHandler(InputElement.KeyDownEvent, OnChildKeyDown, RoutingStrategies.Tunnel);
        // Al abrirse el contenido aún no está medido: nada es enfocable todavía.
        var popup = (Popup)sender;
        if (GetFocusContent(popup)) Dispatcher.UIThread.Post(() => FocusFirst(popup), DispatcherPriority.Loaded);
    }

    private static void OnChildKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || sender is not Control { Parent: Popup { IsOpen: true } popup }) return;
        e.Handled = true;
        popup.IsOpen = false;
        if (popup.PlacementTarget is InputElement trigger) trigger.Focus(NavigationMethod.Tab);
    }
}
