using Avalonia.Controls;

namespace enki.Views;

/// <summary>Cabecera y lista de Hábitos en la interfaz mejorada.</summary>
public partial class EnhancedHabitsPage : UserControl
{
    public EnhancedHabitsPage()
    {
        InitializeComponent();
        EnhancedLayout.FollowWidth(Bar, narrow: 700, tight: 560);
    }
}
