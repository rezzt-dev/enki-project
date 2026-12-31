using Avalonia.Controls;
using Avalonia.Input;

namespace enki.Views;

/// <summary>Elección de idioma de la mejorada (ver <c>EnhancedLanguageSetupView.axaml</c>).</summary>
public partial class EnhancedLanguageSetupView : UserControl
{
    public EnhancedLanguageSetupView() => InitializeComponent();

    private void Background_PointerPressed(object? sender, PointerPressedEventArgs e) => SetupDrag.Begin(this, sender, e);
}
