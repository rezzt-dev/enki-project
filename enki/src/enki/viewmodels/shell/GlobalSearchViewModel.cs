using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using enki.Localization;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>
/// Búsqueda global que consulta en paralelo notas, tarjetas Kanban, tareas Polar (solo si la cuenta
/// está vinculada) y recordatorios. Los resultados se muestran en un popup anclado a la barra de
/// título; al seleccionar uno se invoca el callback de navegación que el shell proporciona.
/// </summary>
public sealed partial class GlobalSearchViewModel : ObservableObject
{
    private readonly Action<GlobalSearchResultViewModel> _onResultSelected;

    /// <summary>Motor compartido con los recuentos de las búsquedas guardadas (FC-08).</summary>
    public GlobalSearchEngine Engine { get; }

    /// <summary>Búsquedas guardadas del vault (FC-08). Las conecta el shell; sin ellas (tests, uso aislado)
    /// el popup sigue buscando, pero no ofrece guardar.</summary>
    public SavedSearchListViewModel? SavedSearches
    {
        get => _savedSearches;
        set
        {
            if (ReferenceEquals(_savedSearches, value)) return;
            if (_savedSearches is not null) _savedSearches.Items.CollectionChanged -= OnSavedSearchesChanged;
            _savedSearches = value;
            if (value is not null) value.Items.CollectionChanged += OnSavedSearchesChanged;
            OnPropertyChanged();
            NotifySearchStateChanged();
        }
    }

    private SavedSearchListViewModel? _savedSearches;

    private void OnSavedSearchesChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) =>
        NotifySearchStateChanged();
    private readonly DispatcherTimer? _searchDebounceTimer;

    /// <summary>
    /// Texto introducido en el cuadro de búsqueda. Cada cambio reinicia un debounce de 200 ms
    /// antes de ejecutar la consulta, igual que el buscador de notas.
    /// </summary>
    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>
    /// Indica si el popup de búsqueda está abierto.
    /// </summary>
    [ObservableProperty]
    private bool _isOpen;

    /// <summary>
    /// Resultados de la última búsqueda.
    /// </summary>
    public ObservableCollection<GlobalSearchResultViewModel> Results { get; } = [];

    /// <summary>
    /// True cuando hay al menos un resultado.
    /// </summary>
    public bool HasResults => Results.Count > 0;

    /// <summary>La fila señalada: la primera al llegar los resultados.</summary>
    public GlobalSearchResultViewModel? SelectedResult => Results.FirstOrDefault(result => result.IsSelected);

    /// <summary>Mueve la señal <paramref name="step"/> filas, dando la vuelta en los extremos.</summary>
    public void MoveSelection(int step)
    {
        if (Results.Count == 0) return;
        var current = SelectedResult is { } selected ? Results.IndexOf(selected) : -1;
        if (current >= 0) Results[current].IsSelected = false;
        Results[((current + step) % Results.Count + Results.Count) % Results.Count].IsSelected = true;
    }

    // ===================== Filtros (FC-08) =====================
    // Los mismos criterios que guarda una búsqueda guardada; cualquier cambio relanza la búsqueda con el
    // mismo debounce que el texto.

    [ObservableProperty]
    private bool _includeNotes = true;

    [ObservableProperty]
    private bool _includeCards = true;

    [ObservableProperty]
    private bool _includeTasks = true;

    [ObservableProperty]
    private bool _includeReminders = true;

    [ObservableProperty]
    private SavedSearchStatus _statusFilter;

    [ObservableProperty]
    private SavedSearchDue _dueFilter;

    partial void OnIncludeNotesChanged(bool value) => OnCriteriaChanged();
    partial void OnIncludeCardsChanged(bool value) => OnCriteriaChanged();
    partial void OnIncludeTasksChanged(bool value) => OnCriteriaChanged();
    partial void OnIncludeRemindersChanged(bool value) => OnCriteriaChanged();
    partial void OnStatusFilterChanged(SavedSearchStatus value) => OnCriteriaChanged();
    partial void OnDueFilterChanged(SavedSearchDue value) => OnCriteriaChanged();

    /// <summary>Los tipos que ofrecen los módulos activos: un chip de un módulo apagado no se enseña.</summary>
    public bool CanFilterNotes => Includes(GlobalSearchResultType.Note);
    public bool CanFilterCards => Includes(GlobalSearchResultType.KanbanCard);
    public bool CanFilterTasks => Includes(GlobalSearchResultType.PolarTask);
    public bool CanFilterReminders => Includes(GlobalSearchResultType.Reminder);

    /// <summary>Estado de la búsqueda en forma de criterios, listo para buscar, contar o guardar.</summary>
    public SavedSearch CurrentCriteria => new()
    {
        Text = SearchText.Trim(),
        IncludeNotes = IncludeNotes,
        IncludeCards = IncludeCards,
        IncludeTasks = IncludeTasks,
        IncludeReminders = IncludeReminders,
        Status = StatusFilter,
        Due = DueFilter
    };

    public bool HasCriteria => CurrentCriteria.HasCriteria;

    /// <summary>Hay algún filtro distinto del predeterminado, así que «limpiar filtros» tiene sentido.</summary>
    public bool HasActiveFilters => !IncludeNotes || !IncludeCards || !IncludeTasks || !IncludeReminders
                                    || StatusFilter != SavedSearchStatus.Any || DueFilter != SavedSearchDue.Any;

    /// <summary>Estado y vencimiento no existen en las notas: con esos filtros las notas se omiten, y el
    /// popup lo explica en vez de dejar al usuario buscando por qué no aparecen.</summary>
    public bool ShowNotesExcludedHint => IncludeNotes && CanFilterNotes && CurrentCriteria.UsesTaskFilters;

    private void OnCriteriaChanged()
    {
        _searchDebounceTimer?.Stop();
        _searchDebounceTimer?.Start();
        if (!_applyingSavedSearch) ActiveSavedSearchId = null;
        NotifySearchStateChanged();
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ClearFilters()
    {
        _applyingSavedSearch = true;
        IncludeNotes = IncludeCards = IncludeTasks = IncludeReminders = true;
        StatusFilter = SavedSearchStatus.Any;
        DueFilter = SavedSearchDue.Any;
        _applyingSavedSearch = false;
        OnCriteriaChanged();
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void SelectStatus(string value)
    {
        if (Enum.TryParse<SavedSearchStatus>(value, out var status)) StatusFilter = status;
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void SelectDue(string value)
    {
        if (Enum.TryParse<SavedSearchDue>(value, out var due)) DueFilter = due;
    }

    // ===================== Guardar y aplicar (FC-08) =====================

    private bool _applyingSavedSearch;

    /// <summary>Búsqueda guardada aplicada ahora mismo, mientras no se toquen sus criterios: guardar con su
    /// mismo nombre la actualiza.</summary>
    [ObservableProperty]
    private string? _activeSavedSearchId;

    [ObservableProperty]
    private bool _isSaveFormOpen;

    [ObservableProperty]
    private string _saveName = string.Empty;

    [ObservableProperty]
    private string _saveError = string.Empty;

    partial void OnSaveNameChanged(string value) => SaveError = string.Empty;

    public bool HasSaveError => SaveError.Length > 0;
    partial void OnSaveErrorChanged(string value) => OnPropertyChanged(nameof(HasSaveError));

    public bool CanSaveSearch => SavedSearches is not null && HasCriteria;

    /// <summary>Lista de búsquedas guardadas en lugar del mensaje inicial cuando no se busca nada.</summary>
    public bool ShowSavedSearches => !HasCriteria && SavedSearches is { HasItems: true };

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void OpenSaveForm()
    {
        if (!CanSaveSearch) return;
        SaveName = SavedSearches!.Find(ActiveSavedSearchId)?.Name ?? SearchText.Trim();
        if (SaveName.Length > SavedSearch.MaxNameLength) SaveName = SaveName[..SavedSearch.MaxNameLength];
        SaveError = string.Empty;
        IsSaveFormOpen = true;
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void CancelSaveForm()
    {
        IsSaveFormOpen = false;
        SaveError = string.Empty;
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ConfirmSave()
    {
        if (SavedSearches is not { } list) return;
        var result = list.Save(CurrentCriteria, SaveName);
        if (result.Error is { } error)
        {
            SaveError = error;
            return;
        }
        IsSaveFormOpen = false;
        _applyingSavedSearch = true;
        ActiveSavedSearchId = result.Search!.Id;
        _applyingSavedSearch = false;
    }

    /// <summary>Abre el popup con los criterios de una búsqueda guardada y la ejecuta.</summary>
    public void ApplySavedSearch(SavedSearch search)
    {
        _applyingSavedSearch = true;
        Results.Clear();
        IsSaveFormOpen = false;
        SearchText = search.Text;
        IncludeNotes = search.IncludeNotes;
        IncludeCards = search.IncludeCards;
        IncludeTasks = search.IncludeTasks;
        IncludeReminders = search.IncludeReminders;
        StatusFilter = search.Status;
        DueFilter = search.Due;
        ActiveSavedSearchId = search.Id;
        _applyingSavedSearch = false;
        IsOpen = true;
        NotifySearchStateChanged();
        _ = SearchAsync();
    }

    /// <summary>
    /// True cuando el usuario ha escrito algo pero no hay resultados.
    /// </summary>
    public bool IsEmpty => !HasResults && HasCriteria;

    /// <summary>
    /// True cuando no hay criterios ni búsquedas guardadas; muestra el mensaje inicial del popup.
    /// </summary>
    public bool ShowSearchPrompt => !HasCriteria && !ShowSavedSearches;

    /// <summary>
    /// True cuando hay texto pero no hay resultados; muestra el estado vacío.
    /// </summary>
    public bool ShowNoResults => IsEmpty && !IsSearching;

    /// <summary>
    /// True mientras las cuatro búsquedas paralelas (notas/Kanban/Polar/recordatorios) están en curso —
    /// evita que el popup muestre "no se encontraron resultados" por un instante antes de que lleguen
    /// los resultados reales.
    /// </summary>
    [ObservableProperty]
    private bool _isSearching;

    /// <summary>Cancela la búsqueda en vuelo anterior cuando llega una nueva (Fase 10,
    /// docs/analisis-proyecto/roadmap.md — "propagar CancellationToken... para cancelar una búsqueda en
    /// vuelo si el usuario seguía tecleando"). El debounce de 200 ms ya evita lanzar una búsqueda por cada
    /// pulsación, pero no evitaba que una búsqueda lenta (vault grande) terminase *después* de una más
    /// reciente y pisara sus resultados con datos obsoletos — este token es lo que de verdad lo resuelve.</summary>
    private CancellationTokenSource? _searchCts;

    private readonly OpenSearchNotes _openNotes;

    /// <summary>El vault ha cambiado desde fuera: la siguiente búsqueda lo vuelve a recorrer.</summary>
    public void ForgetNotes() => _openNotes.Forget();

    partial void OnIsOpenChanged(bool value)
    {
        if (!value) _openNotes.Forget();
    }

    /// <summary>Decide si una familia de resultados se busca (ALT-02): <see cref="MainWindowViewModel"/> la
    /// conecta a los módulos activos, de modo que un módulo desactivado no deja resultados ni gasta
    /// tiempo de búsqueda. Sin proveedor (tests, uso aislado) se busca en todo.</summary>
    public Func<GlobalSearchResultType, bool>? IsSourceEnabled { get; set; }

    private bool Includes(GlobalSearchResultType type) => IsSourceEnabled?.Invoke(type) ?? true;

    public GlobalSearchViewModel(
        VaultService vaultService,
        NoteSearchService noteSearchService,
        KanbanService kanbanService,
        PolarTaskService polarTaskService,
        ReminderService reminderService,
        PolarAuthService polarAuthService,
        Action<GlobalSearchResultViewModel> onResultSelected)
    {
        Engine = new GlobalSearchEngine(vaultService, noteSearchService, kanbanService, polarTaskService, reminderService, polarAuthService);
        _onResultSelected = onResultSelected;
        _openNotes = new OpenSearchNotes(vaultService);

        try
        {
            var dispatcher = Dispatcher.UIThread;
            if (dispatcher is not null)
            {
                _searchDebounceTimer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher)
                {
                    Interval = TimeSpan.FromMilliseconds(200)
                };
                _searchDebounceTimer.Tick += async (_, _) =>
                {
                    _searchDebounceTimer.Stop();
                    await SearchAsync();
                };
            }
        }
        catch (Exception ex)
        {
            // En entornos sin dispatcher (p. ej. tests unitarios) el temporizador simplemente no se crea.
            LogService.Debug($"No se pudo crear el temporizador de búsqueda global: {ex}");
        }
    }

    partial void OnSearchTextChanged(string value) => OnCriteriaChanged();

    partial void OnIsSearchingChanged(bool value) => OnPropertyChanged(nameof(ShowNoResults));

    /// <summary>
    /// Abre el popup, limpia la búsqueda anterior y deja el campo listo para escribir.
    /// </summary>
    public void Open()
    {
        Results.Clear();
        _applyingSavedSearch = true;
        SearchText = string.Empty;
        IncludeNotes = IncludeCards = IncludeTasks = IncludeReminders = true;
        StatusFilter = SavedSearchStatus.Any;
        DueFilter = SavedSearchDue.Any;
        ActiveSavedSearchId = null;
        _applyingSavedSearch = false;
        IsSaveFormOpen = false;
        IsOpen = true;
        NotifySearchStateChanged();
        // Los recuentos de la lista se calculan al enseñarla, no en segundo plano todo el tiempo.
        SavedSearches?.RequestCounts();
    }

    /// <summary>
    /// Cierra el popup.
    /// </summary>
    public void Close() => IsOpen = false;

    /// <summary>
    /// Abre el popup si está cerrado o lo cierra si está abierto.
    /// </summary>
    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    /// <summary>
    /// Invoca el callback de selección para un resultado.
    /// </summary>
    public void OpenResult(GlobalSearchResultViewModel result) => _onResultSelected(result);

    /// <summary>Repite la consulta visible para actualizar fechas y etiquetas de sistema.
    /// La búsqueda anterior se cancela para que no reponga resultados en el idioma previo.</summary>
    public void RefreshLocalizedLabels()
    {
        if (!IsOpen) return;
        _searchCts?.Cancel();
        Results.Clear();
        OnCriteriaChanged();
    }

    private void NotifySearchStateChanged()
    {
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ShowSearchPrompt));
        OnPropertyChanged(nameof(ShowNoResults));
        OnPropertyChanged(nameof(HasCriteria));
        OnPropertyChanged(nameof(HasActiveFilters));
        OnPropertyChanged(nameof(ShowNotesExcludedHint));
        OnPropertyChanged(nameof(CanSaveSearch));
        OnPropertyChanged(nameof(ShowSavedSearches));
        OnPropertyChanged(nameof(CanFilterNotes));
        OnPropertyChanged(nameof(CanFilterCards));
        OnPropertyChanged(nameof(CanFilterTasks));
        OnPropertyChanged(nameof(CanFilterReminders));
    }

    private async Task SearchAsync()
    {
        // Cancela la búsqueda anterior (si seguía en vuelo) antes de lanzar esta — nunca dos tokens vivos
        // a la vez, así que como mucho una búsqueda obsoleta queda cancelándose de fondo.
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        var cts = new CancellationTokenSource();
        _searchCts = cts;
        var token = cts.Token;

        try
        {
            var criteria = CurrentCriteria;
            if (!criteria.HasCriteria)
            {
                Results.Clear();
                NotifySearchStateChanged();
                return;
            }

            IsSearching = true;

            // El .ToList() dentro de cada Task.Run es necesario, no cosmético: SearchType devuelve un
            // IEnumerable perezoso (yield return), así que sin materializarlo aquí el recorrido real del
            // vault/tablero/tareas ocurriría al enumerarlo más abajo (SelectMany/OrderBy), es decir en el
            // hilo de UI tras el await — justo el trabajo que Task.Run pretendía sacar de ese hilo.
            var types = Enum.GetValues<GlobalSearchResultType>()
                .Where(type => GlobalSearchEngine.Includes(criteria, type, IsSourceEnabled))
                .ToArray();
            // Solo las notas necesitan el vault recorrido, y solo cuando hay texto que buscar.
            var notes = types.Contains(GlobalSearchResultType.Note) && !string.IsNullOrWhiteSpace(criteria.Text)
                ? _openNotes.GetAsync()
                : null;

            var tasks = types
                .Select(type => Task.Run(async () =>
                {
                    var list = type == GlobalSearchResultType.Note && notes is not null
                        ? await notes.WaitAsync(token)
                        : null;
                    return Engine.SearchType(criteria, type, token, list).Select(ToResult).ToList();
                }, token))
                .ToArray();

            var results = await Task.WhenAll(tasks);

            var combined = results
                .SelectMany(r => r)
                .OrderBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();

            Results.Clear();
            foreach (var result in combined) Results.Add(result);
            if (Results.Count > 0) Results[0].IsSelected = true;

            IsSearching = false;
            NotifySearchStateChanged();
        }
        catch (OperationCanceledException)
        {
            // Llegó un tecleo más reciente: esta búsqueda ya no importa. No se toca Results/IsSearching —
            // la búsqueda que la reemplazó es la que decide el estado final del popup.
        }
        catch (Exception ex)
        {
            // La búsqueda global no debe romper la app. En caso de fallo inesperado se limpia la
            // lista y se actualiza el estado vacío; el usuario puede intentar de nuevo.
            Results.Clear();
            IsSearching = false;
            NotifySearchStateChanged();
            LogService.Error("La búsqueda global falló", ex);
        }
    }

    private GlobalSearchResultViewModel ToResult(GlobalSearchHit hit) =>
        new(hit.Type, hit.Id, hit.Title, hit.Subtitle, hit.IconKind, hit.Payload, _onResultSelected, hit.CaretOffset);
}
