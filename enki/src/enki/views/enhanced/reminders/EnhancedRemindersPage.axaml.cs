using Avalonia.Controls;

namespace enki.Views;

/// <summary>Cabecera, filtros y lista de Recordatorios en la interfaz mejorada.</summary>
public partial class EnhancedRemindersPage : UserControl
{
    public EnhancedRemindersPage()
    {
        InitializeComponent();
        EnhancedLayout.FollowWidth(Bar, narrow: 700, tight: 560);
    }
}
