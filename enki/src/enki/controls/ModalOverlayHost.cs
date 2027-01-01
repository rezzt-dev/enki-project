using System;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.ViewModels;
using enki.Views;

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

    /// <summary>El formulario que contiene el diálogo. Con él, Escape cierra antes su desplegable abierto y,
    /// si hay cambios sin guardar, pregunta antes de descartarlos.</summary>
    public static readonly StyledProperty<IEditorDraft?> DraftProperty =
        AvaloniaProperty.Register<ModalOverlayHost, IEditorDraft?>(nameof(Draft));

    public IEditorDraft? Draft
    {
        get => GetValue(DraftProperty);
        set => SetValue(DraftProperty, value);
    }

    private IInputElement? _focusBeforeOpen;
    private Control? _discardPrompt;
    private IInputElement? _focusBeforePrompt;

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
        child.RemoveHandler(KeyDownEvent, OnDismissKeyDown);
        child.AddHandler(KeyDownEvent, OnContentKeyDown, RoutingStrategies.Tunnel);
        // Al subir y no al bajar: un desplegable del diálogo abierto se cierra antes que el diálogo.
        child.AddHandler(KeyDownEvent, OnDismissKeyDown, RoutingStrategies.Bubble);
        if (ManagesFocus)
        {
            child.RemoveHandler(LostFocusEvent, OnContentLostFocus);
            child.AddHandler(LostFocusEvent, OnContentLostFocus);
        }
        Dispatcher.UIThread.Post(FocusInitialElement, DispatcherPriority.Loaded);
    }

    // Si el botón con el foco desaparece —el diálogo cambia de paso—, el foco vuelve a la opción segura.
    private void OnContentLostFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Control source) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (!source.IsEffectivelyVisible) FocusInitialElement();
        }, DispatcherPriority.Loaded);
    }

    private void FocusInitialElement()
    {
        if (!IsOpen || Content is not Control card) return;
        var descendants = card.GetVisualDescendants().OfType<InputElement>()
            .Where(c => c.Focusable && c.IsEffectivelyVisible && c.IsEffectivelyEnabled).ToList();
        var buttons = descendants.OfType<Button>().ToList();
        // En la mejorada, «dialog-safe» y «dialog-dismiss» señalan la opción que no cambia nada cuando no es la
        // de «modal-cancel».
        InputElement? marked(string name) => ManagesFocus ? buttons.FirstOrDefault(b => b.Classes.Contains(name)) : null;
        var target = marked("dialog-safe")
                     ?? descendants.OfType<TextBox>().FirstOrDefault<InputElement>()
                     ?? marked("dialog-dismiss")
                     ?? buttons.FirstOrDefault(b => b.Classes.Contains("modal-cancel"));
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
        // Con borrador decide OnDismissKeyDown, al subir.
        if (e.Key != Key.Escape || Draft is not null || CancelCommand is not { } command || !command.CanExecute(null)) return;
        e.Handled = true;
        command.Execute(null);
    }

    /// <summary>Escape en los diálogos con <see cref="Draft"/> y en los de la mejorada sin
    /// <see cref="CancelCommand"/>: pulsa su botón de cerrar o cancelar. Una tarjeta «no-dismiss» obliga a
    /// elegir.</summary>
    private void OnDismissKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || Draft is null && CancelCommand is not null) return;
        if (InterceptDismiss())
        {
            e.Handled = true;
            return;
        }
        if (Content is not Control card || card.Classes.Contains("no-dismiss")) return;
        var (command, parameter) = DismissCommand();
        if (command is null || !command.CanExecute(parameter)) return;
        e.Handled = true;
        command.Execute(parameter);
    }

    private (ICommand? Command, object? Parameter) DismissCommand()
    {
        if (CancelCommand is { } cancel) return (cancel, null);
        if (Content is not Control card) return default;
        var buttons = card.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled).ToList();
        var dismiss = buttons.FirstOrDefault(b => b.Classes.Contains("dialog-dismiss"))
                      ?? buttons.FirstOrDefault(b => b.Classes.Contains("modal-cancel"));
        return (dismiss?.Command, dismiss?.CommandParameter);
    }

    /// <summary>Lo que Escape debe hacer antes de cerrar un formulario: cerrar su desplegable, preguntar si
    /// descartar los cambios o, con la pregunta ya a la vista, seguir editando. Lo llaman también las vistas
    /// que cierran el diálogo con su propio atajo.</summary>
    /// <returns><c>true</c> si la tecla ya está atendida y el diálogo debe seguir abierto.</returns>
    public bool InterceptDismiss()
    {
        if (!IsOpen) return false;
        if (_discardPrompt is not null)
        {
            CloseDiscardPrompt();
            return true;
        }
        if (Draft is not { } draft) return false;
        if (draft.CloseInnerLayer()) return true;
        return draft.HasUnsavedChanges && ShowDiscardPrompt();
    }

    private bool ShowDiscardPrompt()
    {
        if (_popup?.Child is not Panel root || root.Children.OfType<ContentPresenter>().FirstOrDefault() is not { } content)
            return false;

        var (command, parameter) = DismissCommand();
        if (command is null) return false;

        var card = new DiscardChangesCard();
        card.KeepButton.Click += (_, _) => CloseDiscardPrompt();
        card.DiscardButton.Click += (_, _) =>
        {
            CloseDiscardPrompt();
            if (command.CanExecute(parameter)) command.Execute(parameter);
        };
        if (ManagesFocus) EnhancedDialog.Compose(card);

        var veil = new Border();
        veil.Classes.Add("modal-overlay");
        var prompt = new Grid { Children = { veil, card } };
        prompt.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            CloseDiscardPrompt();
        };

        _focusBeforePrompt = TopLevel.GetTopLevel(root)?.FocusManager?.GetFocusedElement();
        // El formulario se queda debajo sin recibir ni el foco ni las teclas.
        content.IsEnabled = false;
        _discardPrompt = prompt;
        root.Children.Add(prompt);
        Dispatcher.UIThread.Post(() => card.KeepButton.Focus(NavigationMethod.Tab), DispatcherPriority.Loaded);
        return true;
    }

    private void CloseDiscardPrompt()
    {
        if (_discardPrompt is not { } prompt || _popup?.Child is not Panel root) return;
        _discardPrompt = null;
        root.Children.Remove(prompt);
        if (root.Children.OfType<ContentPresenter>().FirstOrDefault() is { } content) content.IsEnabled = true;
        var previous = _focusBeforePrompt;
        _focusBeforePrompt = null;
        if (previous is Visual visual && TopLevel.GetTopLevel(visual) is not null)
            previous.Focus(NavigationMethod.Tab);
    }

    private void OnPopupClosed(object? sender, EventArgs e)
    {
        CloseDiscardPrompt();
        _popup?.Child?.RemoveHandler(KeyDownEvent, OnDismissKeyDown);
        _popup?.Child?.RemoveHandler(KeyDownEvent, OnContentKeyDown);
        _popup?.Child?.RemoveHandler(LostFocusEvent, OnContentLostFocus);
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
        // La mejorada limita además el alto de todos sus diálogos; su ancho ya es uno de los dos comunes.
        if ((ConstrainContent || ManagesFocus) && Content is Control card)
        {
            _contentMaxWidth ??= card.MaxWidth;
            _contentMaxHeight ??= card.MaxHeight;
            if (ConstrainContent) card.MaxWidth = Math.Min(_contentMaxWidth.Value, Math.Max(1, _topLevel.Bounds.Width - 32));
            card.MaxHeight = Math.Min(_contentMaxHeight.Value, Math.Max(1, _topLevel.Bounds.Height - 32));
        }
    }
}
