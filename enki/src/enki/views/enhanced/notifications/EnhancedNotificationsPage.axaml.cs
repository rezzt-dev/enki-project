using Avalonia.Controls;

namespace enki.Views;

/// <summary>Cabecera, filtros y lista de Notificaciones en la interfaz mejorada.</summary>
public partial class EnhancedNotificationsPage : UserControl
{
    public EnhancedNotificationsPage()
    {
        InitializeComponent();
        EnhancedLayout.FollowWidth(Bar, narrow: 800, tight: 640);
    }
}
