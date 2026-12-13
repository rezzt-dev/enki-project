using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Bloques de elementos fijados (FC-01) y «Redescubrir» (FC-02) del Dashboard: «un día como hoy»
/// con las notas de esta fecha en años anteriores y una nota al azar que se mantiene todo el día (semilla
/// diaria) hasta que el usuario pide otra. Las notas se leen en el mismo recorrido de fondo que el resumen
/// del vault; los filtros se aplican después sin volver a leer el disco.</summary>
public sealed partial class DashboardViewModel
{
    private const int MaxOnThisDayNotes = 4;

    private List<NoteFile>? _rediscoverPool;
    private DateOnly _rediscoverDay;
    private int _rediscoverShuffle;
    private bool _loadingRediscoverFilters;

    /// <summary>Lista compartida de elementos fijados; la asigna la composición del shell.</summary>
    [ObservableProperty]
    private PinnedListViewModel? _pinned;

    /// <summary>Plantilla de la nota diaria, para reconocer las notas diarias por su nombre aunque el vault
    /// use un formato propio. Sin proveedor se reconoce el <c>yyyy-MM-dd</c> de siempre.</summary>
    public Func<NoteTemplate?>? DailyNoteTemplateProvider { get; set; }

    public ObservableCollection<RediscoverNoteViewModel> OnThisDayNotes { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRandomNote))]
    private RediscoverNoteViewModel? _randomNote;

    /// <summary>Mientras el primer recorrido del vault no ha terminado no se enseñan estados vacíos.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowOnThisDayEmpty))]
    [NotifyPropertyChangedFor(nameof(ShowRandomNoteEmpty))]
    [NotifyPropertyChangedFor(nameof(IsDiskWidgetsLoading))]
    private bool _isRediscoverLoading = true;

    /// <summary>El primer recorrido de disco del resumen del vault aún no ha terminado: los widgets que
    /// dependen de él (etiquetas, composición, nota diaria, escritura, olvidadas, borradores) enseñan
    /// «cargando» en vez de un estado vacío. Es el mismo instante en que termina «Redescubrir».</summary>
    public bool IsDiskWidgetsLoading => IsRediscoverLoading;

    public bool HasOnThisDay => OnThisDayNotes.Count > 0;
    public bool HasRandomNote => RandomNote is not null;
    public bool ShowOnThisDayEmpty => !IsRediscoverLoading && !HasOnThisDay;
    public bool ShowRandomNoteEmpty => !IsRediscoverLoading && !HasRandomNote;

    /// <summary>Popover de filtros de la nota al azar.</summary>
    [ObservableProperty]
    private bool _isRediscoverFilterOpen;

    [RelayCommand]
    private void ToggleRediscoverFilter() => IsRediscoverFilterOpen = !IsRediscoverFilterOpen;

    [ObservableProperty]
    private bool _rediscoverIncludeSessions = true;

    [ObservableProperty]
    private string _rediscoverTag = string.Empty;

    public ObservableCollection<RediscoverAgeOption> RediscoverAgeOptions { get; } = [];

    [ObservableProperty]
    private RediscoverAgeOption? _selectedRediscoverAge;

    /// <summary>Hay algún filtro activo además del ámbito: el botón de filtros se marca como activo.</summary>
    public bool HasRediscoverFilter => RediscoverTag.Trim().Length > 0 || (SelectedRediscoverAge?.Days ?? 0) > 0 ||
                                       !RediscoverIncludeSessions;

    private static readonly int[] AgeChoices = [0, 30, 90, 365];

    /// <summary>Lee los filtros guardados del vault activo. Se llama al construir y en cada
    /// <see cref="Reload"/>, que es también el camino de un cambio de vault; si nada cambió no toca la
    /// lista de antigüedades, para no cerrar un desplegable abierto.</summary>
    private void LoadRediscoverFilters()
    {
        _loadingRediscoverFilters = true;
        var settings = _vaultSettingsService?.Settings;
        RediscoverIncludeSessions = settings?.RediscoverIncludeSessions ?? true;
        RediscoverTag = settings?.RediscoverTag ?? string.Empty;
        var days = settings?.RediscoverMinAgeDays ?? 0;
        if (RediscoverAgeOptions.Count == 0 || SelectedRediscoverAge?.Days != days) RebuildRediscoverAgeOptions(days);
        _loadingRediscoverFilters = false;
        OnPropertyChanged(nameof(HasRediscoverFilter));
    }

    private void RebuildRediscoverAgeOptions() => RebuildRediscoverAgeOptions(SelectedRediscoverAge?.Days ?? 0);

    private void RebuildRediscoverAgeOptions(int days)
    {
        var wasLoading = _loadingRediscoverFilters;
        _loadingRediscoverFilters = true;
        var loc = LocalizationService.Instance;
        RediscoverAgeOptions.Clear();
        foreach (var choice in AgeChoices.Union([days]).Order())
        {
            var label = choice switch
            {
                0 => loc["Dashboard_Rediscover_Age_Any"],
                365 => loc["Dashboard_Rediscover_Age_Year"],
                _ => string.Format(CultureInfo.CurrentCulture, loc["Dashboard_Rediscover_Age_Days"], choice)
            };
            RediscoverAgeOptions.Add(new RediscoverAgeOption(choice, label));
        }
        SelectedRediscoverAge = RediscoverAgeOptions.First(o => o.Days == days);
        _loadingRediscoverFilters = wasLoading;
    }

    partial void OnRediscoverIncludeSessionsChanged(bool value)
    {
        if (_loadingRediscoverFilters || _vaultSettingsService is null) return;
        PersistRediscover(s => s.RediscoverIncludeSessions = value);
        // El ámbito cambia qué notas se leen: hace falta otro recorrido, que ya hace Reload.
        Reload();
    }

    partial void OnRediscoverTagChanged(string value)
    {
        if (_loadingRediscoverFilters || _vaultSettingsService is null) return;
        PersistRediscover(s => s.RediscoverTag = value.Trim());
        RefreshRandomNote();
    }

    partial void OnSelectedRediscoverAgeChanged(RediscoverAgeOption? value)
    {
        if (_loadingRediscoverFilters || _vaultSettingsService is null || value is null) return;
        PersistRediscover(s => s.RediscoverMinAgeDays = value.Days);
        RefreshRandomNote();
    }

    private void PersistRediscover(Action<VaultSettings> change)
    {
        if (_vaultSettingsService is null) return;
        change(_vaultSettingsService.Settings);
        try { _vaultSettingsService.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException)
        {
            // Solo son preferencias de presentación: se aplican igual en esta sesión.
            LogService.Warning("No se pudieron guardar los filtros de la nota al azar", ex);
        }
        OnPropertyChanged(nameof(HasRediscoverFilter));
    }

    /// <summary>Lee, fuera del hilo de la interfaz, las notas entre las que se elige. Las sesiones
    /// bloqueadas no aportan nada: <see cref="VaultService"/> no puede leerlas. Si el bloque está oculto o
    /// su módulo desactivado no se lee nada.</summary>
    /// <param name="allNotes">Todas las notas del vault si otro widget ya las ha leído en este recorrido:
    /// con sesiones incluidas son justo las mismas y no se vuelven a pedir.</param>
    private List<NoteFile>? ReadRediscoverPool(List<NoteFile>? allNotes = null)
    {
        try
        {
            var includeSessions = _vaultSettingsService?.Settings.RediscoverIncludeSessions ?? true;
            if (includeSessions && allNotes is not null) return allNotes;
            return includeSessions
                ? _vaultService.GetAllNotesAcrossVault()
                : _vaultService.GetAllNotesRecursive(_vaultService.VaultPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            LogService.Warning("No se pudieron leer las notas para «Redescubrir»", ex);
            return [];
        }
    }

    private bool IsRediscoverShown() => _vaultService.IsVaultConfigured && IsKeyShown("Rediscover");

    private void ApplyRediscoverPool(List<NoteFile>? pool)
    {
        _rediscoverPool = pool;
        IsRediscoverLoading = false;
        Pinned?.Reload();
        RefreshOnThisDay();
        RefreshRandomNote();
    }

    private void RefreshOnThisDay()
    {
        OnThisDayNotes.Clear();
        if (_rediscoverPool is { Count: > 0 } pool)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            foreach (var match in NoteRediscovery.OnThisDay(pool, today, MaxOnThisDayNotes, DailyNoteTemplateProvider?.Invoke()))
            {
                var label = Plural.Get(match.IsCreation ? "Dashboard_Rediscover_CreatedYearsAgo" : "Dashboard_Rediscover_EditedYearsAgo",
                    match.YearsAgo, match.YearsAgo);
                OnThisDayNotes.Add(new RediscoverNoteViewModel(match.Note, label));
            }
        }
        OnPropertyChanged(nameof(HasOnThisDay));
        OnPropertyChanged(nameof(ShowOnThisDayEmpty));
    }

    /// <summary>La nota al azar del día: misma semilla todo el día, así que repintar o volver al Dashboard no
    /// la cambia. «Otra» avanza la semilla solo para hoy.</summary>
    private void RefreshRandomNote()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (today != _rediscoverDay)
        {
            _rediscoverDay = today;
            _rediscoverShuffle = 0;
        }
        if (_rediscoverPool is not { Count: > 0 } pool)
        {
            RandomNote = null;
            OnPropertyChanged(nameof(ShowRandomNoteEmpty));
            return;
        }
        var template = DailyNoteTemplateProvider?.Invoke();
        var filter = new RediscoveryFilter(RediscoverTag, SelectedRediscoverAge?.Days ?? 0);
        var candidates = NoteRediscovery.ApplyFilter(pool, filter, today, template).ToList();
        // «Otra» no debe devolver la misma nota si hay alternativa.
        var previous = RandomNote?.Note.FullPath;
        var note = NoteRediscovery.PickRandom(candidates, NoteRediscovery.DailySeed(today, _rediscoverShuffle));
        if (note is not null && candidates.Count > 1 && _rediscoverShuffle > 0 && note.FullPath == previous)
            note = NoteRediscovery.PickRandom(candidates.Where(n => n.FullPath != previous), NoteRediscovery.DailySeed(today, _rediscoverShuffle));
        RandomNote = note is null ? null : new RediscoverNoteViewModel(note, note.ModifiedLabel);
        OnPropertyChanged(nameof(ShowRandomNoteEmpty));
    }

    [RelayCommand]
    private void ShuffleRandomNote()
    {
        _rediscoverShuffle++;
        RefreshRandomNote();
    }

    [RelayCommand]
    private void OpenRediscoverNote(RediscoverNoteViewModel? item)
    {
        if (item is not null) _openNote(item.Note);
    }

    [RelayCommand]
    private void ClearRediscoverFilters()
    {
        RediscoverTag = string.Empty;
        SelectedRediscoverAge = RediscoverAgeOptions.FirstOrDefault(o => o.Days == 0);
        RediscoverIncludeSessions = true;
    }
}
