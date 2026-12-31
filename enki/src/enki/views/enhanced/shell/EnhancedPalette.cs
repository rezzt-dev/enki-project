using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Lo común a la paleta, el selector de notas y la búsqueda de la mejorada: al abrir, el foco va al
/// campo; las flechas mueven la fila señalada e Intro la abre. El estado sigue en los ViewModels de siempre.</summary>
public abstract class EnhancedPalette : EnhancedFlyout
{
    /// <summary>El campo de búsqueda.</summary>
    protected abstract TextBox SearchField { get; }

    protected abstract void Close(MainWindowViewModel vm);

    /// <summary>Mueve la fila señalada.</summary>
    protected abstract void Move(MainWindowViewModel vm, int delta);

    /// <summary>Abre la fila señalada.</summary>
    protected abstract void Run(MainWindowViewModel vm);

    /// <summary>Tras llamar <c>InitializeComponent</c>: el campo ya existe. Va en la fase de túnel porque el
    /// propio campo se queda con las flechas.</summary>
    protected void Listen() => SearchField.AddHandler(KeyDownEvent, OnSearchKeyDown, RoutingStrategies.Tunnel);

    protected override void FocusFirst()
    {
        SearchField.Focus();
        SearchField.SelectAll();
    }

    // El campo de búsqueda consume el primer Esc para borrar; con él vacío, o desde una fila, cierra.
    protected override void Close()
    {
        if (DataContext is MainWindowViewModel vm) Close(vm);
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm || e.KeyModifiers != KeyModifiers.None) return;
        switch (e.Key)
        {
            case Key.Down or Key.Up:
                e.Handled = true;
                Move(vm, e.Key == Key.Down ? 1 : -1);
                Dispatcher.UIThread.Post(BringSelectionIntoView, DispatcherPriority.Loaded);
                break;
            case Key.Enter:
                e.Handled = true;
                Run(vm);
                break;
        }
    }

    private void BringSelectionIntoView() => this.GetVisualDescendants().OfType<Button>()
        .FirstOrDefault(button => button.Classes.Contains("active"))?.BringIntoView();
}
