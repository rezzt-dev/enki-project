using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Barra compartida de pestañas, con el manejo de un navegador: la pestaña que se arrastra sigue al
/// puntero y las demás se apartan para abrirle hueco, la franja se desplaza al llegar a un borde o con la
/// rueda, Esc deja todo como estaba, el clic medio cierra y la pestaña elegida siempre queda a la vista. El
/// gesto permanece en la barra y no inicia un arrastre nativo del sistema operativo.</summary>
public partial class EditorTabStripView : UserControl
{
    private const double DragThreshold = 4;
    private const double EdgeZone = 32;
    private const double EdgeStep = 10;
    private const double VerticalTolerance = 24;
    private const double WheelStep = 48;

    private readonly DispatcherTimer _edgeScroll = new() { Interval = TimeSpan.FromMilliseconds(16) };

    /// <summary>Dónde estaba cada pestaña al empezar a arrastrar, en coordenadas de la lista.</summary>
    private readonly List<(Control Tab, double Left, double Width, double Offset)> _slots = [];

    private EditorViewModel? _dragSource;
    private EditorViewModel? _dropTarget;
    private IPointer? _dragPointer;
    private Point _dragStart;
    private Point _position;
    private double _pressX;
    private int _from;
    private int _to;
    private bool _dragging;
    private TopLevel? _keys;
    private NotesViewModel? _watched;

    public EditorTabStripView()
    {
        InitializeComponent();
        AddHandler(PointerMovedEvent, OnTabPointerMoved, RoutingStrategies.Bubble);
        AddHandler(PointerReleasedEvent, OnTabPointerReleased, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
        PointerCaptureLost += (_, _) => ResetDrag();
        _edgeScroll.Tick += (_, _) => ScrollAtEdge();
        AttachedToVisualTree += (_, _) => Watch(Vm);
        DetachedFromVisualTree += (_, _) =>
        {
            ResetDrag();
            Watch(null);
        };
        DataContextChanged += (_, _) =>
        {
            ResetDrag();
            Watch(Vm);
        };
    }

    private NotesViewModel? Vm => DataContext as NotesViewModel;

    /// <summary>Las pestañas de la mejorada traen su propia plantilla y enlazan aquí el mismo gesto.</summary>
    protected void AttachTabGesture(Control tab) => tab.PointerPressed += EditorTab_PointerPressed;

    private void EditorTab_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Border { DataContext: EditorViewModel editor } || Vm is not { } vm) return;
        // El botón de cerrar tiene su propio gesto; no debe seleccionar ni iniciar una reordenación.
        if (e.Source is Visual source &&
            (source is Button || source.GetVisualAncestors().OfType<Button>().Any())) return;

        ResetDrag();
        var properties = e.GetCurrentPoint(this).Properties;
        if (properties.IsMiddleButtonPressed)
        {
            vm.CloseEditorTabCommand.Execute(editor);
            e.Handled = true;
            return;
        }
        if (!properties.IsLeftButtonPressed || !vm.OpenEditors.Contains(editor)) return;

        vm.SelectEditorCommand.Execute(editor);
        _dragSource = editor;
        _dragStart = _position = e.GetPosition(this);
        _pressX = e.GetPosition(Tabs).X;
        _dragPointer = e.Pointer;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void OnTabPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragSource is null || e.Pointer != _dragPointer) return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
            Vm is not { } vm || !vm.OpenEditors.Contains(_dragSource))
        {
            ResetDrag();
            return;
        }

        _position = e.GetPosition(this);
        var delta = _position - _dragStart;
        if (!_dragging && delta.X * delta.X + delta.Y * delta.Y < DragThreshold * DragThreshold) return;
        if (!_dragging && !BeginDrag()) return;
        UpdateDrag();
        e.Handled = true;
    }

    private bool BeginDrag()
    {
        if (Vm is not { } vm || _dragSource is null) return false;
        _slots.Clear();
        for (var i = 0; i < vm.OpenEditors.Count; i++)
        {
            if (Tabs.ContainerFromIndex(i) is not { } tab) return false;
            _slots.Add((tab, tab.Bounds.X, tab.Bounds.Width, 0));
        }

        _from = _to = vm.OpenEditors.IndexOf(_dragSource);
        if (_from < 0) return false;
        _dragging = true;
        Cursor = new Cursor(StandardCursorType.Hand);

        for (var i = 0; i < _slots.Count; i++)
        {
            _slots[i].Tab.Transitions = i == _from ? null : Slide();
            _slots[i].Tab.RenderTransform = null;
        }
        _slots[_from].Tab.ZIndex = 1;
        TabBorder(_slots[_from].Tab)?.Classes.Set("dragging", true);

        _keys = TopLevel.GetTopLevel(this);
        _keys?.AddHandler(KeyDownEvent, OnDragKey, RoutingStrategies.Tunnel);
        _edgeScroll.Start();
        return true;
    }

    /// <summary>Coloca la pestaña arrastrada bajo el puntero y aparta las que ha adelantado.</summary>
    private void UpdateDrag()
    {
        if (!_dragging || Vm is not { } vm) return;
        if (vm.OpenEditors.Count != _slots.Count || this.TranslatePoint(_position, Tabs) is not { } point)
        {
            ResetDrag();
            return;
        }

        var (_, left, width, _) = _slots[_from];
        var last = _slots[^1];
        // Lejos de la franja, en vertical, vuelve a su sitio: así se puede desistir sin soltar.
        var away = _position.Y < -VerticalTolerance || _position.Y > Bounds.Height + VerticalTolerance;
        var moved = away ? 0 : Math.Clamp(point.X - _pressX, _slots[0].Left - left, last.Left + last.Width - left - width);

        // Ocupa el sitio de una vecina cuando su borde delantero pasa la mitad de ella.
        var target = _from;
        while (target + 1 < _slots.Count && left + moved + width > _slots[target + 1].Left + _slots[target + 1].Width / 2) target++;
        while (target > 0 && left + moved < _slots[target - 1].Left + _slots[target - 1].Width / 2) target--;
        _to = target;

        var spacing = _slots.Count > 1 ? _slots[1].Left - _slots[0].Left - _slots[0].Width : 0;
        for (var i = 0; i < _slots.Count; i++)
        {
            var offset = i == _from ? moved
                : i > _from && i <= target ? -(width + spacing)
                : i < _from && i >= target ? width + spacing
                : 0;
            var slot = _slots[i];
            if (slot.Offset == offset && slot.Tab.RenderTransform is not null) continue;
            slot.Tab.RenderTransform = Translate(offset);
            _slots[i] = slot with { Offset = offset };
        }

        SetDropTarget(away ? null : vm.OpenEditors[target]);
    }

    private void ScrollAtEdge()
    {
        if (!_dragging || this.TranslatePoint(_position, TabScroll) is not { } point) return;
        var step = point.X < EdgeZone ? -EdgeStep : point.X > TabScroll.Viewport.Width - EdgeZone ? EdgeStep : 0;
        if (step == 0 || !ScrollBy(step)) return;
        TabScroll.UpdateLayout();
        UpdateDrag();
    }

    private bool ScrollBy(double distance)
    {
        var limit = Math.Max(0, TabScroll.Extent.Width - TabScroll.Viewport.Width);
        var offset = Math.Clamp(TabScroll.Offset.X + distance, 0, limit);
        if (offset == TabScroll.Offset.X) return false;
        TabScroll.Offset = new Vector(offset, TabScroll.Offset.Y);
        return true;
    }

    // La rueda vertical desplaza la franja, como en un navegador.
    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (e.Delta.X != 0 || e.Delta.Y == 0 || !ScrollBy(-e.Delta.Y * WheelStep)) return;
        e.Handled = true;
    }

    private void OnDragKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        ResetDrag();
        e.Handled = true;
    }

    private void SetDropTarget(EditorViewModel? target)
    {
        if (_dropTarget is not null) _dropTarget.IsDropTarget = false;
        _dropTarget = target == _dragSource ? null : target;
        if (_dropTarget is not null) _dropTarget.IsDropTarget = true;
    }

    private void OnTabPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragSource is null || e.Pointer != _dragPointer) return;
        var source = _dragSource;
        var drop = _dragging && e.InitialPressMouseButton == MouseButton.Left;
        if (drop)
        {
            _position = e.GetPosition(this);
            UpdateDrag();
            drop = _dragging;
        }

        // Dónde queda a la vista al soltarla, para que de ahí se asiente en su sitio sin saltos.
        var to = _to;
        var settle = 0d;
        if (drop)
        {
            var (_, left, width, offset) = _slots[_from];
            var place = to > _from ? _slots[to].Left + _slots[to].Width - width : _slots[to].Left;
            settle = left + offset - place;
        }

        ResetDrag();
        e.Handled = true;
        if (!drop || Vm is not { } vm || !vm.OpenEditors.Contains(source)) return;
        if (to < vm.OpenEditors.Count) vm.ReorderEditor(source, vm.OpenEditors[to]);
        Settle(source, settle);
    }

    private void Settle(EditorViewModel editor, double from)
    {
        if (from == 0 || Vm is not { } vm) return;
        Tabs.UpdateLayout();
        if (Tabs.ContainerFromIndex(vm.OpenEditors.IndexOf(editor)) is not { } tab) return;
        tab.Transitions = null;
        tab.RenderTransform = Translate(from);
        Dispatcher.UIThread.Post(() =>
        {
            tab.Transitions = Slide();
            tab.RenderTransform = Translate(0);
        }, DispatcherPriority.Background);
    }

    private void ResetDrag()
    {
        var pointer = _dragPointer;
        _dragPointer = null;
        _dragSource = null;
        _dragging = false;
        _edgeScroll.Stop();
        _keys?.RemoveHandler(KeyDownEvent, OnDragKey);
        _keys = null;
        SetDropTarget(null);
        foreach (var (tab, _, _, _) in _slots)
        {
            tab.Transitions = null;
            tab.RenderTransform = null;
            tab.ZIndex = 0;
            TabBorder(tab)?.Classes.Set("dragging", false);
        }
        _slots.Clear();
        ClearValue(CursorProperty);
        if (pointer?.Captured == this) pointer.Capture(null);
    }

    private static Border? TabBorder(Control container) => container.GetVisualDescendants().OfType<Border>()
        .FirstOrDefault(border => border.Classes.Contains("editor-tab"));

    private static TransformOperations Translate(double x) =>
        TransformOperations.Parse(string.Create(CultureInfo.InvariantCulture, $"translateX({x}px)"));

    // Con las animaciones sutiles desactivadas la duración es cero y las pestañas saltan a su sitio.
    private Transitions Slide() =>
    [
        new TransformOperationsTransition
        {
            Property = RenderTransformProperty,
            Duration = this.TryFindResource("MotionInteractionDuration", out var value) && value is TimeSpan duration
                ? duration : TimeSpan.Zero,
            Easing = new CubicEaseOut(),
        },
    ];

    // ===================== La pestaña elegida, a la vista =====================

    private void Watch(NotesViewModel? vm)
    {
        if (ReferenceEquals(vm, _watched)) return;
        if (_watched is not null)
        {
            _watched.PropertyChanged -= OnWatchedChanged;
            _watched.OpenEditors.CollectionChanged -= OnTabsChanged;
        }
        _watched = vm;
        if (vm is null) return;
        vm.PropertyChanged += OnWatchedChanged;
        vm.OpenEditors.CollectionChanged += OnTabsChanged;
        QueueReveal();
    }

    private void OnWatchedChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NotesViewModel.ActiveEditor)) QueueReveal();
    }

    private void OnTabsChanged(object? sender, NotifyCollectionChangedEventArgs e) => QueueReveal();

    private void QueueReveal() => Dispatcher.UIThread.Post(() =>
    {
        // Mientras se pulsa o se arrastra, la franja no se mueve sola bajo el puntero.
        if (_dragSource is not null || _watched is not { ActiveEditor: { } active } vm) return;
        Tabs.ContainerFromIndex(vm.OpenEditors.IndexOf(active))?.BringIntoView();
    }, DispatcherPriority.Background);
}
