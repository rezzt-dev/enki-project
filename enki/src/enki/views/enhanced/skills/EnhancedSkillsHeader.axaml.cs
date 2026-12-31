using Avalonia.Controls;

namespace enki.Views;

/// <summary>Cabecera de Habilidades en la interfaz mejorada. Sin sitio sobra primero el recuento y después
/// el rótulo de crear.</summary>
public partial class EnhancedSkillsHeader : UserControl
{
    private const double NarrowWidth = 700;
    private const double TightWidth = 560;

    public EnhancedSkillsHeader()
    {
        InitializeComponent();
        Bar.SizeChanged += (_, e) =>
        {
            Bar.Classes.Set("narrow", e.NewSize.Width < NarrowWidth);
            Bar.Classes.Set("tight", e.NewSize.Width < TightWidth);
        };
    }
}
