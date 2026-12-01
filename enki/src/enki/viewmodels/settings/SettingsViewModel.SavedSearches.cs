using CommunityToolkit.Mvvm.ComponentModel;

namespace enki.ViewModels;

/// <summary>Ajustes › General › Búsquedas guardadas (FC-08): si se cuentan los resultados en vivo. Contarlos
/// recorre el vault entero por cada búsqueda guardada que esté a la vista; en un vault muy grande o un equipo
/// lento puede no compensar. Apagarlo no borra ni cambia ninguna búsqueda: solo deja de enseñar cifras.</summary>
public sealed partial class SettingsViewModel
{
    [ObservableProperty]
    private bool _savedSearchLiveCounts;

#pragma warning disable MVVMTK0034 // La carga asigna el campo sin disparar el guardado.
    private void LoadSavedSearchPreferences()
    {
        _savedSearchLiveCounts = _settingsService.Settings.SavedSearchLiveCounts;
        OnPropertyChanged(nameof(SavedSearchLiveCounts));
    }
#pragma warning restore MVVMTK0034

    partial void OnSavedSearchLiveCountsChanged(bool value)
    {
        _settingsService.Settings.SavedSearchLiveCounts = value;
        _settingsService.Save();
    }
}
