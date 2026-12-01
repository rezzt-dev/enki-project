using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Resultado de guardar una búsqueda: la búsqueda guardada o el motivo, ya traducido, por el que no
/// se pudo.</summary>
public sealed record SavedSearchSaveResult(SavedSearch? Search, string? Error);

/// <summary>Búsquedas globales guardadas del vault (FC-08): una sola instancia compartida por el popup de
/// búsqueda, los fijados y la paleta de comandos. Guarda en <see cref="VaultSettings.SavedSearches"/>, con
/// el mismo «copia, guarda y solo entonces publica» que los fijados. Los recuentos se calculan con el mismo
/// motor que el popup (<see cref="GlobalSearchEngine"/>), en segundo plano y solo cuando algo los enseña: al
/// abrir el popup sin consulta, y para las fijadas, que están a la vista en el Dashboard y en Notas. Un cambio
/// de datos los marca para recalcular con un retardo, para no recorrer el vault en cada pulsación.</summary>
public sealed partial class SavedSearchListViewModel : ObservableObject
{
    /// <summary>Límite de búsquedas guardadas: la lista del popup deja de ser un acceso rápido con más.</summary>
    public const int MaximumItems = 50;

    private static readonly TimeSpan RecountDelay = TimeSpan.FromSeconds(1.5);

    private readonly VaultSettingsService _vaultSettingsService;
    private readonly SettingsService _settingsService;
    private readonly GlobalSearchEngine _engine;
    private readonly PinnedItemsService? _pinnedItems;
    private readonly NotificationService? _notificationService;
    private readonly Action<SavedSearch> _apply;
    private readonly DispatcherTimer? _recountTimer;
    private CancellationTokenSource? _countCts;
    private bool _saving;
    private bool _countAllPending;

    /// <summary>Módulos activos, igual que en el popup: un módulo apagado no suma en el recuento.</summary>
    public Func<GlobalSearchResultType, bool>? IsSourceEnabled { get; set; }

    public ObservableCollection<SavedSearchItemViewModel> Items { get; } = [];

    public bool HasItems => Items.Count > 0;

    public bool LiveCountsEnabled => _settingsService.Settings.SavedSearchLiveCounts;

    /// <summary>Se dispara al cambiar la lista (alta, baja o criterios), para refrescar los fijados y la paleta.</summary>
    public event Action? Changed;

    public SavedSearchListViewModel(VaultSettingsService vaultSettingsService, SettingsService settingsService,
        GlobalSearchEngine engine, PinnedItemsService? pinnedItems, NotificationService? notificationService,
        Action<SavedSearch> apply)
    {
        _vaultSettingsService = vaultSettingsService;
        _settingsService = settingsService;
        _engine = engine;
        _pinnedItems = pinnedItems;
        _notificationService = notificationService;
        _apply = apply;

        _vaultSettingsService.SettingsChanged += OnVaultSettingsChanged;
        _settingsService.SettingsChanged += OnAppSettingsChanged;
        if (_pinnedItems is not null) _pinnedItems.Changed += RefreshPinnedState;

        try
        {
            if (Dispatcher.UIThread is { } dispatcher)
            {
                _recountTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = RecountDelay };
                _recountTimer.Tick += async (_, _) =>
                {
                    _recountTimer.Stop();
                    var all = _countAllPending;
                    _countAllPending = false;
                    await RefreshCountsAsync(pinnedOnly: !all);
                };
            }
        }
        catch (Exception ex)
        {
            LogService.Debug($"No se pudo crear el temporizador de recuentos: {ex}");
        }

        Reload();
    }

    /// <summary>Vuelve a leer la lista del vault (al arrancar y al cambiar de vault).</summary>
    public void Reload()
    {
        _countCts?.Cancel();
        Items.Clear();
        foreach (var search in _vaultSettingsService.Settings.SavedSearches)
            Items.Add(new SavedSearchItemViewModel(search));
        RefreshPinnedState();
        OnPropertyChanged(nameof(HasItems));
        Changed?.Invoke();
        ScheduleRecount(all: false);
    }

    /// <summary>Cualquier guardado de los ajustes del vault avisa; solo se reconstruye la lista si cambió de
    /// verdad (otro vault, o una edición fuera de esta lista), para no perder los recuentos en cada ajuste.</summary>
    private void OnVaultSettingsChanged()
    {
        if (_saving) return;
        var current = _vaultSettingsService.Settings.SavedSearches;
        if (current.Count == Items.Count && current.Zip(Items).All(pair => ReferenceEquals(pair.First, pair.Second.Search))) return;
        Reload();
    }

    public SavedSearchItemViewModel? Find(string? id) =>
        id is null ? null : Items.FirstOrDefault(i => string.Equals(i.Id, id, StringComparison.Ordinal));

    /// <summary>Guarda los criterios con <paramref name="name"/>. Un nombre que ya existe (sin distinguir
    /// mayúsculas) sustituye los criterios de esa búsqueda conservando su identificador, así que sus fijados
    /// siguen funcionando. Nunca lanza: los errores de validación y de disco vuelven en el resultado.</summary>
    public SavedSearchSaveResult Save(SavedSearch criteria, string name)
    {
        var loc = LocalizationService.Instance;
        name = (name ?? string.Empty).Trim();
        if (name.Length == 0) return new(null, loc["SavedSearch_Error_NameRequired"]);
        if (name.Length > SavedSearch.MaxNameLength) return new(null, loc["SavedSearch_Error_NameTooLong"]);
        if (!criteria.HasCriteria) return new(null, loc["SavedSearch_Error_Empty"]);
        if (!criteria.IncludesAnyType) return new(null, loc["SavedSearch_Error_NoTypes"]);

        var settings = _vaultSettingsService.Settings;
        var existing = settings.SavedSearches.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is null && settings.SavedSearches.Count >= MaximumItems)
            return new(null, string.Format(System.Globalization.CultureInfo.CurrentCulture, loc["SavedSearch_Error_Limit"], MaximumItems));

        var saved = criteria.Clone();
        saved.Name = name;
        saved.Text = criteria.Text.Trim();
        if (existing is not null)
        {
            saved.Id = existing.Id;
            saved.CreatedUtc = existing.CreatedUtc;
        }

        var next = settings.SavedSearches.Select(s => ReferenceEquals(s, existing) ? saved : s).ToList();
        if (existing is null) next.Add(saved);
        if (!TryPersist(next)) return new(null, loc["SavedSearch_Error_SaveFailed"]);

        if (Find(saved.Id) is { } item) item.Update(saved);
        else Items.Add(new SavedSearchItemViewModel(saved) { IsPinned = IsPinned(saved.Id) });
        OnPropertyChanged(nameof(HasItems));
        Changed?.Invoke();
        ScheduleRecount(all: true);
        return new(saved, null);
    }

    [RelayCommand]
    private void Apply(SavedSearchItemViewModel? item)
    {
        if (item is null) return;
        ResetPendingDelete();
        _apply(item.Search);
    }

    /// <summary>Primera pulsación: pide confirmación en la propia fila. Segunda: la borra y la quita de los
    /// fijados. Borrar una búsqueda nunca toca las notas, tarjetas ni recordatorios que encontraba.</summary>
    [RelayCommand]
    private void Delete(SavedSearchItemViewModel? item)
    {
        if (item is null) return;
        if (!item.IsDeletePending)
        {
            ResetPendingDelete();
            item.IsDeletePending = true;
            return;
        }

        var next = _vaultSettingsService.Settings.SavedSearches.Where(s => s.Id != item.Id).ToList();
        if (!TryPersist(next))
        {
            item.IsDeletePending = false;
            NotifyFailure();
            return;
        }

        Items.Remove(item);
        OnPropertyChanged(nameof(HasItems));
        try
        {
            _pinnedItems?.Unpin(PinnedItemKind.GlobalSearch, item.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException)
        {
            PinnedFailure.Notify(_notificationService, ex);
        }
        Changed?.Invoke();
    }

    [RelayCommand]
    private void TogglePin(SavedSearchItemViewModel? item)
    {
        if (item is null || _pinnedItems is null) return;
        if (PinnedFailure.TryToggle(_pinnedItems, _notificationService, PinnedItemKind.GlobalSearch, item.Id))
            item.IsPinned = IsPinned(item.Id);
    }

    /// <summary>El popup va a enseñar la lista: cuenta todas las búsquedas (sin esperar al retardo).</summary>
    public void RequestCounts()
    {
        if (!LiveCountsEnabled || Items.Count == 0) return;
        _recountTimer?.Stop();
        _countAllPending = false;
        _ = RefreshCountsAsync(pinnedOnly: false);
    }

    /// <summary>Notas, tarjetas, tareas o recordatorios han cambiado: los recuentos visibles se recalculan
    /// tras un breve retardo, agrupando ráfagas de cambios en una sola pasada.</summary>
    public void NotifyDataChanged() => ScheduleRecount(all: Items.Any(i => i.HasCount && !i.IsPinned));

    private void ScheduleRecount(bool all)
    {
        if (!LiveCountsEnabled || Items.Count == 0 || _recountTimer is null) return;
        _countAllPending |= all;
        _recountTimer.Stop();
        _recountTimer.Start();
    }

    /// <summary>Recalcula los recuentos en segundo plano. <paramref name="pinnedOnly"/> limita el trabajo a
    /// las búsquedas fijadas, las únicas a la vista fuera del popup. Una pasada nueva cancela la anterior.</summary>
    public async Task RefreshCountsAsync(bool pinnedOnly = false)
    {
        _countCts?.Cancel();
        _countCts?.Dispose();
        if (!LiveCountsEnabled) return;

        var cts = new CancellationTokenSource();
        _countCts = cts;
        var token = cts.Token;
        var targets = Items.Where(i => !pinnedOnly || i.IsPinned).ToList();
        foreach (var item in targets) item.IsCounting = true;

        try
        {
            var isSourceEnabled = IsSourceEnabled;
            var searches = targets.Select(i => i.Search).ToList();
            var counts = await Task.Run(() => searches.Select(s => _engine.Count(s, isSourceEnabled, token)).ToList(), token);
            if (token.IsCancellationRequested) return;
            for (var i = 0; i < targets.Count; i++)
                if (ReferenceEquals(targets[i].Search, searches[i])) targets[i].Count = counts[i];
        }
        catch (OperationCanceledException)
        {
            // Una pasada más reciente decide los recuentos.
        }
        catch (Exception ex)
        {
            LogService.Warning("No se pudieron calcular los recuentos de las búsquedas guardadas", ex);
        }
        finally
        {
            if (ReferenceEquals(_countCts, cts))
                foreach (var item in targets) item.IsCounting = false;
        }
    }

    public void RefreshLocalizedLabels()
    {
        foreach (var item in Items) item.RefreshLocalizedLabels();
    }

    private void OnAppSettingsChanged()
    {
        OnPropertyChanged(nameof(LiveCountsEnabled));
        if (LiveCountsEnabled)
        {
            if (Items.Any(i => i.IsPinned)) ScheduleRecount(all: false);
            return;
        }
        // Apagado: se descartan los recuentos para no enseñar cifras que ya no se mantienen al día.
        _recountTimer?.Stop();
        _countCts?.Cancel();
        foreach (var item in Items)
        {
            item.Count = null;
            item.IsCounting = false;
        }
    }

    private void RefreshPinnedState()
    {
        foreach (var item in Items) item.IsPinned = IsPinned(item.Id);
    }

    private bool IsPinned(string id) => _pinnedItems?.IsPinned(PinnedItemKind.GlobalSearch, id) ?? false;

    private void ResetPendingDelete()
    {
        foreach (var item in Items) item.IsDeletePending = false;
    }

    /// <summary>Aplica la lista nueva solo si se guarda; si el disco falla, deja la anterior intacta.</summary>
    private bool TryPersist(List<SavedSearch> next)
    {
        var settings = _vaultSettingsService.Settings;
        var previous = settings.SavedSearches;
        settings.SavedSearches = next;
        _saving = true;
        try
        {
            _vaultSettingsService.Save();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException or InvalidOperationException)
        {
            settings.SavedSearches = previous;
            LogService.Warning("No se pudieron guardar las búsquedas guardadas", ex);
            return false;
        }
        finally
        {
            _saving = false;
        }
    }

    private void NotifyFailure() =>
        _notificationService?.PushLocalized(
            LocalizedTextFormatter.Format("SavedSearch_Notify_SaveFailed_Title"),
            LocalizedTextFormatter.Format("SavedSearch_Error_SaveFailed"),
            NotificationSeverity.Error);
}
