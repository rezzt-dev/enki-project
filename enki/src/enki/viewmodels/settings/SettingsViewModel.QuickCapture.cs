using CommunityToolkit.Mvvm.ComponentModel;

namespace enki.ViewModels;

/// <summary>Ajustes › General › Captura rápida (FC-03): si la captura entiende lenguaje natural y qué tipos de
/// elemento reconoce. Solo cambia cómo se interpreta lo que se escribe a partir de ese momento: lo ya
/// capturado no se toca, y lo que no se interpreta se guarda tal cual en el título.</summary>
public sealed partial class SettingsViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChooseQuickCaptureKinds))]
    private bool _quickCaptureNaturalLanguageEnabled;

    [ObservableProperty]
    private bool _quickCaptureParseDates;

    [ObservableProperty]
    private bool _quickCaptureParsePriority;

    [ObservableProperty]
    private bool _quickCaptureParseTags;

    /// <summary>Los tipos solo se eligen con el intérprete encendido; apagado, conservan su valor para
    /// cuando se vuelva a encender.</summary>
    public bool CanChooseQuickCaptureKinds => QuickCaptureNaturalLanguageEnabled;

#pragma warning disable MVVMTK0034 // La carga asigna campos sin disparar los callbacks de guardado.
    /// <summary>Lee las preferencias al construir Ajustes y al abrir otro vault.</summary>
    private void LoadQuickCapturePreferences()
    {
        var settings = _settingsService.Settings;
        _quickCaptureNaturalLanguageEnabled = settings.QuickCaptureNaturalLanguageEnabled;
        _quickCaptureParseDates = settings.QuickCaptureParseDates;
        _quickCaptureParsePriority = settings.QuickCaptureParsePriority;
        _quickCaptureParseTags = settings.QuickCaptureParseTags;
        OnPropertyChanged(nameof(QuickCaptureNaturalLanguageEnabled));
        OnPropertyChanged(nameof(CanChooseQuickCaptureKinds));
        OnPropertyChanged(nameof(QuickCaptureParseDates));
        OnPropertyChanged(nameof(QuickCaptureParsePriority));
        OnPropertyChanged(nameof(QuickCaptureParseTags));
    }
#pragma warning restore MVVMTK0034

    partial void OnQuickCaptureNaturalLanguageEnabledChanged(bool value)
    {
        _settingsService.Settings.QuickCaptureNaturalLanguageEnabled = value;
        _settingsService.Save();
    }

    partial void OnQuickCaptureParseDatesChanged(bool value)
    {
        _settingsService.Settings.QuickCaptureParseDates = value;
        _settingsService.Save();
    }

    partial void OnQuickCaptureParsePriorityChanged(bool value)
    {
        _settingsService.Settings.QuickCaptureParsePriority = value;
        _settingsService.Save();
    }

    partial void OnQuickCaptureParseTagsChanged(bool value)
    {
        _settingsService.Settings.QuickCaptureParseTags = value;
        _settingsService.Save();
    }
}
