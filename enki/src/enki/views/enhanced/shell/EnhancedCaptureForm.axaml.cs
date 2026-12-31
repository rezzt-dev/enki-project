using Avalonia.Controls;
using Avalonia.Input;

namespace enki.Views;

/// <summary>Formulario de captura de la mejorada (ver <c>EnhancedCaptureForm.axaml</c>).</summary>
public partial class EnhancedCaptureForm : UserControl
{
    public EnhancedCaptureForm() => InitializeComponent();

    /// <summary>Deja el teclado en el texto, al final del borrador.</summary>
    public void FocusEditor()
    {
        CaptureTextBox.Focus(NavigationMethod.Tab);
        CaptureTextBox.CaretIndex = CaptureTextBox.Text?.Length ?? 0;
    }
}
