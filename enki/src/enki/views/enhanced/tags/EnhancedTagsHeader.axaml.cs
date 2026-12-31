using Avalonia.Controls;

namespace enki.Views;

/// <summary>Cabecera de Etiquetas en la interfaz mejorada. Sin sitio sobra primero el recuento y después el
/// rótulo de fusionar.</summary>
public partial class EnhancedTagsHeader : UserControl
{
    private const double NarrowWidth = 700;
    private const double TightWidth = 560;

    public EnhancedTagsHeader()
    {
        InitializeComponent();
        Bar.SizeChanged += (_, e) =>
        {
            Bar.Classes.Set("narrow", e.NewSize.Width < NarrowWidth);
            Bar.Classes.Set("tight", e.NewSize.Width < TightWidth);
        };
    }
}
