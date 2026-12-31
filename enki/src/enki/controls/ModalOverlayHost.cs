using System;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace enki.Controls;

/// <summary>
/// Wraps a "modal card" (confirmation dialogs, editors, detail panels) in a <see cref="Popup"/>
/// anchored to the window's <see cref="TopLevel"/> instead of the page it's declared in — the
/// previous pattern (a plain <c>Border Classes="modal-overlay"</c> nested inside each page's own
/// Grid) could never visually escape that page's bounds, so the sidebar and the custom title bar's
/// floating buttons (search, notifications, minimize/maximize/close) stayed clickable underneath it.
/// Sizing/placement is done in code-behind against <see cref="TopLevel.Bounds"/> rather than XAML
/// bindings because the popup's content detaches into the window's overlay layer once open, and a
/// compiled <c>$parent[Window]</c> binding path is not guaranteed to resolve across both the
/// ControlTemplate boundary and that detach in the same hop.
/// </summary>
public sealed class ModalOverlayHost : ContentControl
{
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<ModalOverlayHost, bool>(nameof(IsOpen));

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <summary>Restringe la tarjeta al área visible de la ventana. Su cuerpo debe permitir desplazamiento.</summary>
    public static readonly StyledProperty<bool> ConstrainContentProperty =
        AvaloniaProperty.Register<ModalOverlayHost, bool>(nameof(ConstrainContent));

    public bool ConstrainContent
    {
        get => GetValue(ConstrainContentProperty);
        set => SetValue(ConstrainContentProperty, value);
    }

    /// <summary>Teclado del diálogo, opcional y explícito: con un comando asignado, Escape lo ejecuta, al
    /// abrir el foco va al primer campo de texto (o, si no hay, al botón <c>modal-cancel</c>, la opción
    /// segura de una confirmación destructiva) y al cerrar vuelve a donde estaba. Es explícito y no se
    /// deduce de la clase <c>modal-cancel</c> porque algunos diálogos la usan para acciones que no son
    /// «cancelar» (p. ej. «Editar» en el detalle de tarea). Pendiente de adoptar en el resto de diálogos
    /// (<c>.docs/agent-docs/ui-ux-audit.md</c>, T7).</summary>
    public static readonly StyledProperty<ICommand?> CancelCommandProperty =
        AvaloniaProperty.Register<ModalOverlayHost, ICommand?>(nameof(CancelCommand));

    public ICommand? CancelCommand
    {
        get => GetValue(CancelCommandProperty);
        set => SetValue(CancelCommandProperty, value);
    }

    /// <summary>La interfaz mejorada lo activa por estilo en todos los diálogos: al abrir, el foco entra (al
    /// primer campo, a la opción segura o, si no hay ninguna de las dos, a la tarjeta) y al cerrar vuelve a donde
    /// estaba. Escape sigue dependiendo de <see cref="CancelCommand"/>.</summary>
    public static readonly StyledProperty<bool> ManagesFocusProperty =
        AvaloniaProperty.Register<ModalOverlayHost, bool>(nameof(ManagesFocus));

    public bool ManagesFocus
    {
        get => GetValue(ManagesFocusProperty);
        set => SetValue(ManagesFocusProperty, value);
    }

    private IInputElement? _focusBeforeOpen;

    private double? _contentMaxWidth;
    private double? _contentMaxHeight;
    private Popup? _popup;
    private TopLevel? _topLevel;
    private IDisposable? _boundsSubscription;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_popup is not null)
        {
            _popup.Opened -= OnPopupOpened;
            _popup.Closed -= OnPopupClosed;
        }
        _popup = e.NameScope.Find<Popup>("PART_Popup");
        if (_popup is not null)
        {
            _popup.Opened += OnPopupOpened;
            _popup.Closed += OnPopupClosed;
        }
        AttachToTopLevel();
    }

    private void OnPopupOpened(object? sender, EventArgs e)
    {
        if (CancelCommand is null && !ManagesFocus || _popup?.Child is not { } child) return;

        _focusBeforeOpen = _topLevel?.FocusManager?.GetFocusedElement();
        // El contenido del Popup vive en su propia raíz de entrada: el manejador va en él.
        child.RemoveHandler(KeyDownEvent, OnContentKeyDown);
        child.AddHandler(KeyDownEvent, OnContentKeyDown, RoutingStrategies.Tunnel);
        Dispatcher.UIThread.Post(FocusInitialElement, DispatcherPriority.Loaded);
    }

    private void FocusInitialElement()
    {
        if (!IsOpen || Content is not Control card) return;
        var descendants = card.GetVisualDescendants().OfType<InputElement>()
            .Where(c => c.Focusable && c.IsEffectivelyVisible && c.IsEffectivelyEnabled).ToList();
        var target = descendants.OfType<TextBox>().FirstOrDefault<InputElement>()
                     ?? descendants.OfType<Button>().FirstOrDefault(b => b.Classes.Contains("modal-cancel"));
        if (ManagesFocus)
        {
            // Un diálogo que ya se ha colocado el foco él mismo lo conserva.
            if (TopLevel.GetTopLevel(card)?.FocusManager?.GetFocusedElement() is Visual focused
                && (ReferenceEquals(focused, card) || card.IsVisualAncestorOf(focused))) return;
            if (target is null)
            {
                card.Focusable = true;
                target = card;
            }
        }
        target?.Focus(NavigationMethod.Tab);
    }

    private void OnContentKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || CancelCommand is not { } command || !command.CanExecute(null)) return;
        e.Handled = true;
        command.Execute(null);
    }

    private void OnPopupClosed(object? sender, EventArgs e)
    {
        _popup?.Child?.RemoveHandler(KeyDownEvent, OnContentKeyDown);
        var previous = _focusBeforeOpen;
        _focusBeforeOpen = null;
        if (previous is Visual { } visual && TopLevel.GetTopLevel(visual) is not null)
            previous.Focus(NavigationMethod.Tab);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AttachToTopLevel();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _boundsSubscription?.Dispose();
        _boundsSubscription = null;
        _topLevel = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void AttachToTopLevel()
    {
        var topLevel = this.FindAncestorOfType<TopLevel>();
        if (topLevel is null || _popup is null || ReferenceEquals(topLevel, _topLevel))
        {
            return;
        }

        _boundsSubscription?.Dispose();
        _topLevel = topLevel;
        _popup.PlacementTarget = topLevel;
        SyncSize();
        _boundsSubscription = topLevel.GetObservable(TopLevel.BoundsProperty).Subscribe(_ => SyncSize());
    }

    private void SyncSize()
    {
        if (_popup is null || _topLevel is null)
        {
            return;
        }

        _popup.Width = _topLevel.Bounds.Width;
        _popup.Height = _topLevel.Bounds.Height;
        if (ConstrainContent && Content is Control card)
        {
            _contentMaxWidth ??= card.MaxWidth;
            _contentMaxHeight ??= card.MaxHeight;
            card.MaxWidth = Math.Min(_contentMaxWidth.Value, Math.Max(1, _topLevel.Bounds.Width - 32));
            card.MaxHeight = Math.Min(_contentMaxHeight.Value, Math.Max(1, _topLevel.Bounds.Height - 32));
        }
    }
}
