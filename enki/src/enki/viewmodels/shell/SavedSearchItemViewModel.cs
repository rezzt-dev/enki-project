using System.Collections.Generic;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using enki.Localization;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Una búsqueda guardada (FC-08) tal como la enseñan el popup de búsqueda y los fijados: nombre,
/// resumen de criterios y recuento en vivo. El recuento lo rellena <see cref="SavedSearchListViewModel"/>.</summary>
public sealed partial class SavedSearchItemViewModel(SavedSearch search) : ObservableObject
{
    public SavedSearch Search { get; private set; } = search;
    public string Id => Search.Id;
    public string Name => Search.Name;

    /// <summary>Criterios en una línea: «"informe" · tarjetas, tareas · pendientes · vencidas».</summary>
    public string Summary => BuildSummary(Search);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountLabel), nameof(HasCount), nameof(CountAccessibleName))]
    private int? _count;

    [ObservableProperty]
    private bool _isCounting;

    [ObservableProperty]
    private bool _isPinned;

    /// <summary>La primera pulsación de «eliminar» pide confirmación en la propia fila.</summary>
    [ObservableProperty]
    private bool _isDeletePending;

    public bool HasCount => Count is not null;

    public string CountLabel => Count switch
    {
        null => string.Empty,
        > GlobalSearchEngine.MaxCountedResults => GlobalSearchEngine.MaxCountedResults.ToString(CultureInfo.CurrentCulture) + "+",
        { } value => value.ToString(CultureInfo.CurrentCulture)
    };

    public string CountAccessibleName => Count is null ? string.Empty
        : string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["SavedSearch_CountAccessible"], CountLabel);

    public string PinAccessibleName => string.Format(CultureInfo.CurrentCulture,
        LocalizationService.Instance[IsPinned ? "SavedSearch_UnpinNamed" : "SavedSearch_PinNamed"], Name);

    public string DeleteAccessibleName => string.Format(CultureInfo.CurrentCulture,
        LocalizationService.Instance["SavedSearch_DeleteNamed"], Name);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void CancelDelete() => IsDeletePending = false;

    partial void OnIsPinnedChanged(bool value) => OnPropertyChanged(nameof(PinAccessibleName));

    /// <summary>Sustituye los criterios (al guardar encima con el mismo nombre). El recuento anterior ya no
    /// vale.</summary>
    public void Update(SavedSearch search)
    {
        Search = search;
        Count = null;
        RefreshLocalizedLabels();
    }

    public void RefreshLocalizedLabels()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(CountLabel));
        OnPropertyChanged(nameof(CountAccessibleName));
        OnPropertyChanged(nameof(PinAccessibleName));
        OnPropertyChanged(nameof(DeleteAccessibleName));
    }

    public static string BuildSummary(SavedSearch search)
    {
        var loc = LocalizationService.Instance;
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(search.Text)) parts.Add("“" + search.Text.Trim() + "”");

        var allTypes = search.IncludeNotes && search.IncludeCards && search.IncludeTasks && search.IncludeReminders;
        if (!allTypes)
        {
            var types = new List<string>();
            if (search.IncludeNotes && !search.UsesTaskFilters) types.Add(loc["Search_Filter_Notes"]);
            if (search.IncludeCards) types.Add(loc["Search_Filter_Cards"]);
            if (search.IncludeTasks) types.Add(loc["Search_Filter_Tasks"]);
            if (search.IncludeReminders) types.Add(loc["Search_Filter_Reminders"]);
            parts.Add(string.Join(", ", types).ToLower(CultureInfo.CurrentCulture));
        }

        if (search.Status != SavedSearchStatus.Any) parts.Add(loc["Search_Status_" + search.Status].ToLower(CultureInfo.CurrentCulture));
        if (search.Due != SavedSearchDue.Any) parts.Add(loc["Search_Due_" + search.Due].ToLower(CultureInfo.CurrentCulture));
        return string.Join(" · ", parts);
    }
}
