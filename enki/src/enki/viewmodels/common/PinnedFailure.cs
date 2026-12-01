using System;
using System.Globalization;
using System.IO;
using enki.Localization;
using enki.Models;
using enki.Services;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Aviso común cuando no se puede guardar un cambio en los fijados (lista llena o error de disco).</summary>
public static class PinnedFailure
{
    public static void Notify(NotificationService? notifications, Exception ex)
    {
        if (ex is InvalidOperationException)
        {
            notifications?.PushLocalized(
                LocalizedTextFormatter.Format("Notification_PinnedFull_Title"),
                LocalizedTextFormatter.Format("Notification_PinnedFull_Message", PinnedItemsService.MaximumItems),
                NotificationSeverity.Warning);
            return;
        }
        LogService.Warning("No se pudo guardar la lista de elementos fijados", ex);
        notifications?.PushLocalized(
            LocalizedTextFormatter.Format("Notification_VaultWriteFailed_Title"),
            VaultFailureReasons.DescribeLocalized(ex),
            NotificationSeverity.Error);
    }

    /// <summary>Fija o quita un elemento avisando de cualquier fallo. Devuelve si la operación se completó.</summary>
    public static bool TryToggle(PinnedItemsService service, NotificationService? notifications, PinnedItemKind kind, string target)
    {
        try
        {
            service.Toggle(kind, target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException or InvalidOperationException)
        {
            Notify(notifications, ex);
            return false;
        }
    }
}
