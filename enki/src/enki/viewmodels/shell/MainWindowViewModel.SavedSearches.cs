using System.Collections.Generic;
using System.Globalization;
using enki.Localization;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Búsquedas globales guardadas (FC-08) en el shell: una lista compartida por el popup de búsqueda,
/// los fijados y la paleta de comandos. En su propio archivo parcial, como el resto de piezas transversales.</summary>
public sealed partial class MainWindowViewModel
{
    public SavedSearchListViewModel? SavedSearches { get; private set; }

    /// <summary>Se compone junto a los fijados, porque una búsqueda guardada se puede fijar. Usa el mismo motor
    /// y el mismo filtro de módulos activos que el popup.</summary>
    private void InitializeSavedSearches()
    {
        SavedSearches = new SavedSearchListViewModel(_vaultSettingsService, _settingsService, GlobalSearch.Engine,
            _pinnedItemsService, _notificationService, search => GlobalSearch.ApplySavedSearch(search))
        {
            IsSourceEnabled = GlobalSearch.IsSourceEnabled
        };
        GlobalSearch.SavedSearches = SavedSearches;
        OnPropertyChanged(nameof(SavedSearches));
    }

    /// <summary>«Abrir búsqueda guardada: …» en la paleta, una por búsqueda.</summary>
    private void AddSavedSearchCommandPaletteItems(List<CommandPaletteItem> items)
    {
        if (SavedSearches is not { } list) return;
        foreach (var item in list.Items)
        {
            var search = item.Search;
            items.Add(new CommandPaletteItem(
                string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["CommandPalette_Action_OpenSavedSearchFormat"], item.Name),
                MaterialIconKind.Magnify, () => GlobalSearch.ApplySavedSearch(search)));
        }
    }
}
