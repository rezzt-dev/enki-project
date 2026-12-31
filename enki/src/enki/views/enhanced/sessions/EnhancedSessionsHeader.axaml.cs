using Avalonia.Controls;

namespace enki.Views;

/// <summary>Cabecera de Sesiones en la interfaz mejorada. Sin sitio, primero se queda en icono el asistente y
/// después el recuento y «Abrir en notas».</summary>
public partial class EnhancedSessionsHeader : UserControl
{
    private const double NarrowWidth = 800;
    private const double TightWidth = 640;

    public EnhancedSessionsHeader()
    {
        InitializeComponent();
        Bar.SizeChanged += (_, e) =>
        {
            Bar.Classes.Set("narrow", e.NewSize.Width < NarrowWidth);
            Bar.Classes.Set("tight", e.NewSize.Width < TightWidth);
        };
    }
}
