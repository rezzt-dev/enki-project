using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Panel de búsqueda y reemplazo del editor Markdown.</summary>
public sealed partial class FindReplaceViewModel : ObservableObject, IDisposable
{
    /// <summary>Debounces <see cref="RefreshStatus"/> against every keystroke in the search box — it
    /// triggers a full-document scan for match count/position, which on a long note added up on each
    /// character typed (análisis §4.2, Fase 8). Same delay/restart-on-Tick pattern as
    /// <see cref="EditorOutlineViewModel"/>'s own debounce timer.</summary>
    private readonly DispatcherTimer _refreshStatusTimer;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _replaceText = string.Empty;

    [ObservableProperty]
    private bool _matchCase;

    /// <summary>Solo coincidencias que sean una palabra completa (letras con tilde y ñ incluidas).</summary>
    [ObservableProperty]
    private bool _wholeWord;

    /// <summary>Interpreta la búsqueda como expresión regular .NET; el reemplazo admite <c>$1</c>.</summary>
    [ObservableProperty]
    private bool _useRegex;

    /// <summary>Error de la última búsqueda (patrón no válido o demasiado costoso). Mientras lo hay no se
    /// selecciona ni se reemplaza nada.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusLabel))]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private TextSearchError _error;

    /// <summary>Se recogieron <see cref="NoteTextSearch.MaxMatches"/> coincidencias y puede haber más.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusLabel))]
    private bool _isTruncated;

    public bool HasError => Error != TextSearchError.None;

    /// <summary>Opciones actuales en el formato de <see cref="NoteTextSearch"/>.</summary>
    public TextSearchOptions Options => new(MatchCase, WholeWord, UseRegex);

    [ObservableProperty]
    private bool _isReplaceMode;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private int _currentMatchIndex;

    [ObservableProperty]
    private int _totalMatches;

    public string StatusLabel => Error switch
    {
        TextSearchError.InvalidPattern => LocalizationService.Instance["Editor_FindReplace_InvalidPattern"],
        TextSearchError.Timeout => LocalizationService.Instance["Editor_FindReplace_Timeout"],
        _ when IsTruncated => string.Format(CultureInfo.CurrentCulture,
            LocalizationService.Instance["Editor_FindReplace_TooManyMatches"], NoteTextSearch.MaxMatches),
        _ when TotalMatches == 0 => LocalizationService.Instance["Editor_FindReplace_NoMatches"],
        _ => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Editor_FindReplace_MatchStatus"], CurrentMatchIndex + 1, TotalMatches)
    };

    public FindReplaceViewModel()
    {
        _refreshStatusTimer = new DispatcherTimer { Interval = EditorDebounce.Delay };
        _refreshStatusTimer.Tick += (_, _) =>
        {
            _refreshStatusTimer.Stop();
            RefreshStatus();
        };
    }

    /// <summary>Refresca las etiquetas localizadas cuando <see cref="MainWindowViewModel"/> coordina
    /// un cambio de idioma en tiempo real (i18n Fase 4).</summary>
    public void RefreshLocalizedLabels() => OnPropertyChanged(nameof(StatusLabel));

    public void ScheduleRefreshStatus()
    {
        _refreshStatusTimer.Stop();
        _refreshStatusTimer.Start();
    }

    partial void OnSearchTextChanged(string value) => ScheduleRefreshStatus();
    partial void OnMatchCaseChanged(bool value) => ScheduleRefreshStatus();
    partial void OnWholeWordChanged(bool value) => ScheduleRefreshStatus();
    partial void OnUseRegexChanged(bool value) => ScheduleRefreshStatus();
    // Runs on both open (to show the initial match count) and close (so the code-behind clears the
    // "highlight all matches" overlay instead of leaving it shading a panel that's no longer open) —
    // immediate, not debounced, since neither is a per-keystroke event.
    partial void OnIsOpenChanged(bool value) => RefreshStatus();

    /// <summary>Se dispara cuando el panel necesita interactuar con el editor (buscar siguiente,
    /// reemplazar, etc.). El código detrás de la vista responde ejecutando la operación sobre
    /// el <c>TextEditor</c> real y reportando el resultado.</summary>
    public event Action<FindReplaceOperation, string, string, bool>? OperationRequested;

    [RelayCommand]
    private void FindNext() => OperationRequested?.Invoke(FindReplaceOperation.FindNext, SearchText, ReplaceText, MatchCase);

    [RelayCommand]
    private void FindPrevious() => OperationRequested?.Invoke(FindReplaceOperation.FindPrevious, SearchText, ReplaceText, MatchCase);

    [RelayCommand]
    private void Replace() => OperationRequested?.Invoke(FindReplaceOperation.Replace, SearchText, ReplaceText, MatchCase);

    [RelayCommand]
    private void ReplaceAll() => OperationRequested?.Invoke(FindReplaceOperation.ReplaceAll, SearchText, ReplaceText, MatchCase);

    [RelayCommand]
    private void Close() => IsOpen = false;

    public void ReportStatus(int currentIndex, int total, TextSearchError error = TextSearchError.None, bool truncated = false)
    {
        CurrentMatchIndex = currentIndex;
        TotalMatches = total;
        Error = error;
        IsTruncated = truncated;
        OnPropertyChanged(nameof(StatusLabel));
    }

    public void Dispose()
    {
        _refreshStatusTimer.Stop();
        OperationRequested = null;
        GC.SuppressFinalize(this);
    }

    public void RefreshStatus()
    {
        OperationRequested?.Invoke(FindReplaceOperation.RefreshStatus, SearchText, ReplaceText, MatchCase);
    }
}

public enum FindReplaceOperation
{
    FindNext,
    FindPrevious,
    Replace,
    ReplaceAll,
    RefreshStatus
}
