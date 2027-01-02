using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Threading;
using enki.Services;

namespace enki.Views;

/// <summary>Construye cada sección al abrirla por primera vez —o al precargarla al arrancar— y conserva su
/// árbol visual durante la vida del vault. Las secciones ocultas no participan en medida, dibujo ni entrada;
/// mantenerlas ancladas evita destruir las cachés nativas del editor al navegar.</summary>
public sealed class SectionHost : Panel
{
    public static readonly StyledProperty<object?> PageProperty =
        AvaloniaProperty.Register<SectionHost, object?>(nameof(Page));
    public static readonly StyledProperty<object?> ScopeProperty =
        AvaloniaProperty.Register<SectionHost, object?>(nameof(Scope));

    private readonly Dictionary<Type, Control> _views = [];
    private readonly Dictionary<Type, ScrollMemory> _pendingScroll = [];
    private Control? _activeView;
    private bool _released;

    public object? Page { get => GetValue(PageProperty); set => SetValue(PageProperty, value); }
    public object? Scope { get => GetValue(ScopeProperty); set => SetValue(ScopeProperty, value); }

    /// <summary>Construye la vista de <paramref name="page"/> sin mostrarla, para que al navegar hacia ella
    /// solo haya que hacerla visible. Si la sección ya tiene vista, no hace nada.</summary>
    public void Preload(object page) => GetOrBuildView(page);

    /// <summary>Retira las vistas mientras el panel sigue en la ventana, para que cada una reciba su aviso de
    /// salida del árbol y suelte sus suscripciones. El panel no vuelve a construir ninguna: sigue enlazado al
    /// ViewModel hasta que se recoge y, sin esto, montaría vistas sueltas al cambiar de sección.</summary>
    /// <returns>El desplazamiento de cada sección, incluidas las que aún no habían recuperado el suyo.</returns>
    public IReadOnlyDictionary<Type, ScrollMemory> Release()
    {
        _released = true;
        foreach (var (type, view) in _views)
            if (ScrollMemory.Capture(view) is { IsEmpty: false } memory) _pendingScroll[type] = memory;
        // Una sección precargada y aún sin mostrar no ha montado lo que va dentro de sus controles de contenido
        // —el editor de Notas, ya suscrito—, así que no recibiría el aviso. Se monta antes de retirarla.
        foreach (var view in _views.Values) view.IsVisible = true;
        UpdateLayout();
        ClearViews();
        // Copia: al desconectarse después, este panel vacía la suya.
        return new Dictionary<Type, ScrollMemory>(_pendingScroll);
    }

    /// <summary>Devuelve a cada sección su desplazamiento: a la visible ahora y a las demás cuando se abran.</summary>
    public void RestoreScroll(IReadOnlyDictionary<Type, ScrollMemory> memories)
    {
        foreach (var (type, memory) in memories) _pendingScroll[type] = memory;
        if (_activeView is not null) RestorePending(_activeView);
    }

    // En segundo plano: la vista se coloca antes en su posición inicial (el calendario, en la hora actual).
    private void RestorePending(Control view)
    {
        if (view.DataContext is { } page && _pendingScroll.Remove(page.GetType(), out var memory))
            Dispatcher.UIThread.Post(() => memory.Restore(view), DispatcherPriority.Background);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ScopeProperty)
        {
            ClearViews();
            // Otro vault: las posiciones guardadas ya no describen nada.
            _pendingScroll.Clear();
            // El binding de Page puede cambiar en el mismo ciclo al abrir otro vault.
            Dispatcher.UIThread.Post(ShowPage, DispatcherPriority.Loaded);
        }
        else if (change.Property == PageProperty) ShowPage();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ShowPage();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ClearViews();
        base.OnDetachedFromVisualTree(e);
    }

    private void ClearViews()
    {
        var retired = _views.Values.ToList();
        Children.Clear();
        _views.Clear();
        _activeView = null;
        // Una vista descartada sigue en memoria hasta que se recoge: sin su DataContext, sus opciones no reescriben
        // en el ViewModel cuando este cambia, ni cuando otra vista sin montar marca la suya.
        foreach (var view in retired) view.DataContext = null;
    }

    private void ShowPage()
    {
        if (Page is not { } page)
        {
            if (_activeView is not null) _activeView.IsVisible = false;
            _activeView = null;
            return;
        }

        if (GetOrBuildView(page) is not { } view) return;
        if (ReferenceEquals(_activeView, view)) return;
        if (_activeView is not null) _activeView.IsVisible = false;
        _activeView = view;
        view.IsVisible = true;
        RestorePending(view);
    }

    /// <summary>Devuelve la vista ya construida para <paramref name="page"/> o la crea oculta y la ancla.
    /// Reconstruye la vista si el DataContext guardado apunta a otra instancia del ViewModel.</summary>
    private Control? GetOrBuildView(object page)
    {
        if (_released) return null;
        var type = page.GetType();
        if (_views.TryGetValue(type, out var view))
        {
            if (ReferenceEquals(view.DataContext, page)) return view;
            Children.Remove(view);
            _views.Remove(type);
            if (ReferenceEquals(_activeView, view)) _activeView = null;
        }

        using var span = InteractionTrace.Measure("Sección.Construir", type.Name);
        var built = DesignViews.CreateEnhanced(type) ?? this.FindDataTemplate(page)?.Build(page);
        if (built is null) return null;
        built.DataContext = page;
        built.IsVisible = false;
        _views.Add(type, built);
        Children.Add(built);
        return built;
    }
}
