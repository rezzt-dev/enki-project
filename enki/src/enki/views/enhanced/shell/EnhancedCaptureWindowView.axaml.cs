using Avalonia.Controls;
using Avalonia.Input;

namespace enki.Views;

/// <summary>Mini-ventana de captura de la mejorada (ver <c>EnhancedCaptureWindowView.axaml</c>).</summary>
public partial class EnhancedCaptureWindowView : UserControl
{
    public EnhancedCaptureWindowView() => InitializeComponent();

    public void FocusEditor() => Form.FocusEditor();

    private void Header_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) (TopLevel.GetTopLevel(this) as Window)?.BeginMoveDrag(e);
    }
}
