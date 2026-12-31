using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Panel de avisos de la mejorada (ver <c>EnhancedNotificationsPanel.axaml</c>).</summary>
public partial class EnhancedNotificationsPanel : EnhancedFlyout
{
    public EnhancedNotificationsPanel() => InitializeComponent();

    protected override void Close()
    {
        if (DataContext is NotificationCenterViewModel vm) vm.IsOpen = false;
    }

    // El menú «Aplazar» se despliega bajo la fila: si queda fuera, se trae a la vista.
    private void Snooze_Click(object? sender, RoutedEventArgs e)
    {
        var row = (sender as Control)?.FindAncestorOfType<StackPanel>();
        Dispatcher.UIThread.Post(() => row?.BringIntoView(), DispatcherPriority.Background);
    }
}
