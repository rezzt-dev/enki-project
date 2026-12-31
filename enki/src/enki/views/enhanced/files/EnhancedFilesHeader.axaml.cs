using Avalonia.Controls;

namespace enki.Views;

/// <summary>Cabecera de Archivos en la interfaz mejorada. Sin sitio —el panel del asistente la estrecha—
/// primero sobra el recuento y después el rótulo de importar.</summary>
public partial class EnhancedFilesHeader : UserControl
{
    private const double NarrowWidth = 800;
    private const double TightWidth = 640;

    public EnhancedFilesHeader()
    {
        InitializeComponent();
        Bar.SizeChanged += (_, e) =>
        {
            Bar.Classes.Set("narrow", e.NewSize.Width < NarrowWidth);
            Bar.Classes.Set("tight", e.NewSize.Width < TightWidth);
        };
    }
}
