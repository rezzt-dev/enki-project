using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Ajustes › Apariencia › Icono de la barra de tareas. Guardar la imagen y aplicarla al sistema es
/// cosa de <see cref="TaskbarIconService"/>; aquí solo está la elección, la vista previa y los avisos.</summary>
public sealed partial class SettingsViewModel
{
    private readonly TaskbarIconService _taskbarIconService;

    [ObservableProperty]
    private bool _useCustomTaskbarIcon;

    [ObservableProperty]
    private Bitmap? _taskbarIconPreview;

    [ObservableProperty]
    private string? _taskbarIconSizeLabel;

    public bool HasCustomTaskbarIcon => _taskbarIconService.HasImage;

    partial void OnUseCustomTaskbarIconChanged(bool value)
    {
        if (value && !HasCustomTaskbarIcon)
        {
            UseCustomTaskbarIcon = false;
            return;
        }
        // Importar y quitar ya dejan el ajuste aplicado antes de actualizar esta propiedad.
        if (_settingsService.Settings.UseCustomTaskbarIcon != value) _taskbarIconService.SetEnabled(value);
    }

    [RelayCommand]
    private async Task ChooseTaskbarIcon()
    {
        var topLevel = App.MainWindowRef is not null ? TopLevel.GetTopLevel(App.MainWindowRef) : null;
        if (topLevel?.StorageProvider is null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = LocalizationService.Instance["Settings_Appearance_TaskbarIcon_PickerTitle"],
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType(LocalizationService.Instance["Settings_Appearance_BrandLogo_ImageFileType"])
                {
                    Patterns = BrandLogoService.PickerPatterns
                }
            ]
        });

        var source = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (!string.IsNullOrWhiteSpace(source)) ImportTaskbarIcon(source);
    }

    /// <summary>Separado del diálogo para que las pruebas recorran el camino real.</summary>
    internal void ImportTaskbarIcon(string sourcePath)
    {
        var result = _taskbarIconService.Import(sourcePath);
        if (!result.Success)
        {
            _notificationService.PushLocalized(
                LocalizedTextFormatter.Format("Notification_TaskbarIconImportFailed_Title"),
                DescribeBrandLogoFailure(result.Failure),
                Models.NotificationSeverity.Error);
            return;
        }

        RefreshTaskbarIconPreview();
        UseCustomTaskbarIcon = true;
        _notificationService.PushLocalized(
            LocalizedTextFormatter.Format("Notification_TaskbarIconImported_Title"),
            LocalizedTextFormatter.Format("Notification_BrandLogoImported_Message",
                FileSizeFormatter.Format(result.Logo?.Bytes ?? 0)),
            Models.NotificationSeverity.Success);
    }

    [RelayCommand]
    private void RemoveTaskbarIcon()
    {
        if (!_taskbarIconService.Remove()) return;

        UseCustomTaskbarIcon = false;
        RefreshTaskbarIconPreview();
        _notificationService.PushLocalized(
            LocalizedTextFormatter.Format("Notification_TaskbarIconRemoved_Title"),
            LocalizedTextFormatter.Format("Notification_TaskbarIconRemoved_Message"),
            Models.NotificationSeverity.Info);
    }

    private void RefreshTaskbarIconPreview()
    {
        var info = _taskbarIconService.Describe();
        TaskbarIconPreview = info is null
            ? null
            : BrandLogoImage.Decode(_taskbarIconService.RenderImage(), BrandLogoImage.PreviewPixels);
        TaskbarIconSizeLabel = info is null
            ? null
            : $"{info.PixelWidth} × {info.PixelHeight} px · {FileSizeFormatter.Format(info.Bytes)}";
        OnPropertyChanged(nameof(HasCustomTaskbarIcon));
    }
}
