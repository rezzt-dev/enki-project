using Avalonia.Controls;
using Avalonia.Input;

namespace enki.Views;

/// <summary>Elección de almacén de la mejorada (ver <c>EnhancedVaultSetupView.axaml</c>).</summary>
public partial class EnhancedVaultSetupView : UserControl
{
    public EnhancedVaultSetupView() => InitializeComponent();

    private void Background_PointerPressed(object? sender, PointerPressedEventArgs e) => SetupDrag.Begin(this, sender, e);
}
