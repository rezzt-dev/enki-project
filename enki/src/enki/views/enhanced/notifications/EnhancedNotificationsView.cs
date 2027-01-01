namespace enki.Views;

/// <summary>Notificaciones de la mejorada. Hereda los diálogos; la página es una lista con el margen de
/// 64 px.</summary>
public sealed class EnhancedNotificationsView : NotificationsView
{
    public EnhancedNotificationsView() => EnhancedLayout.Replace(Page, new EnhancedNotificationsPage());
}
