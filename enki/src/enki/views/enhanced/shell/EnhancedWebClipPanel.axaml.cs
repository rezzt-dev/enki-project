using Avalonia.Input;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Desplegable «Guardar página web» de la mejorada (ver <c>EnhancedWebClipPanel.axaml</c>).</summary>
public partial class EnhancedWebClipPanel : EnhancedFlyout
{
    public EnhancedWebClipPanel() => InitializeComponent();

    protected override void FocusFirst()
    {
        UrlBox.Focus(NavigationMethod.Tab);
        UrlBox.SelectAll();
    }

    protected override void Close()
    {
        if (DataContext is MainWindowViewModel vm) vm.WebClip.CancelCommand.Execute(null);
    }

    private void UrlBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainWindowViewModel vm) return;
        e.Handled = true;
        if (vm.WebClip.SaveCommand.CanExecute(null)) vm.WebClip.SaveCommand.Execute(null);
    }
}
