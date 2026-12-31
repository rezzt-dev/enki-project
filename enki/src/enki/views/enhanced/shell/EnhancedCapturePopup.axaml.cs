using enki.ViewModels;

namespace enki.Views;

/// <summary>Desplegable de captura de la mejorada (ver <c>EnhancedCapturePopup.axaml</c>).</summary>
public partial class EnhancedCapturePopup : EnhancedFlyout
{
    public EnhancedCapturePopup() => InitializeComponent();

    // Capturar es «apuntar antes de que se olvide»: se abre escribiendo.
    protected override void FocusFirst() => Form.FocusEditor();

    protected override void Close()
    {
        if (DataContext is QuickCaptureViewModel vm) vm.IsOpen = false;
    }
}
