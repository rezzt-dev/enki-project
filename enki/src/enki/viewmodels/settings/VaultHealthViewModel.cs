using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Una fila del informe: el problema y, si se puede arreglar por lotes, si está seleccionado.</summary>
public sealed partial class VaultHealthIssueViewModel(VaultHealthIssue issue, string vaultRoot,
    Action<VaultHealthIssueViewModel>? open = null) : ObservableObject
{
    [RelayCommand]
    private void Open() => open?.Invoke(this);

    public VaultHealthIssue Issue { get; } = issue;
    public string Title => Issue.Title;
    public bool CanSelect => Issue.CanMoveToTrash;

    /// <summary>Ruta relativa al vault, para distinguir dos notas con el mismo título.</summary>
    public string RelativePath => string.IsNullOrWhiteSpace(vaultRoot) ? Issue.Path
        : Path.GetRelativePath(vaultRoot, Issue.Path).Replace(Path.DirectorySeparatorChar, '/');

    public string Detail => Issue.Kind switch
    {
        VaultHealthIssueKind.BrokenLink => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["VaultHealth_Detail_Broken"], Issue.Detail),
        VaultHealthIssueKind.DuplicateTitle => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["VaultHealth_Detail_Duplicate"], Issue.Detail),
        VaultHealthIssueKind.UnusedAttachment => FileSizeFormatter.Format(Issue.SizeBytes),
        _ => Issue.Detail
    };

    public bool HasDetail => Detail.Length > 0;

    public string OpenAccessibleName => string.Format(CultureInfo.CurrentCulture,
        LocalizationService.Instance[Issue.IsNote ? "VaultHealth_OpenNoteNamed" : "VaultHealth_RevealFileNamed"], Title);

    [ObservableProperty]
    private bool _isSelected;

    public void RefreshLocalizedLabels()
    {
        OnPropertyChanged(nameof(Detail));
        OnPropertyChanged(nameof(HasDetail));
        OnPropertyChanged(nameof(OpenAccessibleName));
    }
}

/// <summary>Un tipo de problema del informe, plegable, con su lista y —si el tipo lo admite— la selección y
/// el «mover a la papelera» con confirmación en línea.</summary>
public sealed partial class VaultHealthGroupViewModel : ObservableObject
{
    private readonly Action<VaultHealthGroupViewModel> _moveToTrash;

    public VaultHealthIssueKind Kind { get; }
    public ObservableCollection<VaultHealthIssueViewModel> Items { get; } = [];
    public bool CanMoveToTrash => Kind is VaultHealthIssueKind.EmptyNote or VaultHealthIssueKind.UnusedAttachment;

    public string Label => LocalizationService.Instance["VaultHealth_Kind_" + Kind];
    public string Description => LocalizationService.Instance["VaultHealth_KindDescription_" + Kind];
    public string CountLabel => Items.Count.ToString(CultureInfo.CurrentCulture);

    public MaterialIconKind Icon => Kind switch
    {
        VaultHealthIssueKind.BrokenLink => MaterialIconKind.LinkVariantOff,
        VaultHealthIssueKind.OrphanNote => MaterialIconKind.CircleOutline,
        VaultHealthIssueKind.DuplicateTitle => MaterialIconKind.ContentDuplicate,
        VaultHealthIssueKind.EmptyNote => MaterialIconKind.FileOutline,
        VaultHealthIssueKind.UnusedAttachment => MaterialIconKind.PaperclipOff,
        _ => MaterialIconKind.Weight
    };

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isConfirmPending;

    public int SelectedCount => Items.Count(i => i.IsSelected);
    public bool HasSelection => SelectedCount > 0;

    public string MoveLabel => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["VaultHealth_MoveSelected"], SelectedCount);
    public string ConfirmQuestion => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["VaultHealth_ConfirmMove"], SelectedCount);

    public VaultHealthGroupViewModel(VaultHealthIssueKind kind, Action<VaultHealthGroupViewModel> moveToTrash)
    {
        Kind = kind;
        _moveToTrash = moveToTrash;
    }

    public void Add(VaultHealthIssueViewModel item)
    {
        item.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(VaultHealthIssueViewModel.IsSelected)) return;
            IsConfirmPending = false;
            NotifySelection();
        };
        Items.Add(item);
    }

    private void NotifySelection()
    {
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(MoveLabel));
        OnPropertyChanged(nameof(ConfirmQuestion));
    }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;

    [RelayCommand]
    private void SelectAll()
    {
        var select = Items.Any(i => !i.IsSelected);
        foreach (var item in Items) item.IsSelected = select;
    }

    [RelayCommand]
    private void RequestMove()
    {
        if (HasSelection) IsConfirmPending = true;
    }

    [RelayCommand]
    private void CancelMove() => IsConfirmPending = false;

    [RelayCommand]
    private void ConfirmMove()
    {
        if (!IsConfirmPending || !HasSelection) return;
        IsConfirmPending = false;
        _moveToTrash(this);
    }

    public void RefreshLocalizedLabels()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(CountLabel));
        NotifySelection();
        foreach (var item in Items) item.RefreshLocalizedLabels();
    }
}

/// <summary>Ajustes › Mantenimiento › Salud del vault (FC-07). Analiza bajo demanda —nunca solo—, en segundo
/// plano, y enseña el informe agrupado por tipo. Solo las notas vacías y los adjuntos sin uso se arreglan por
/// lotes, siempre a la papelera, con confirmación y comprobando cada elemento justo antes de moverlo. El
/// informe se puede guardar como nota. El umbral de «archivo grande» y si las notas diarias cuentan como
/// huérfanas son preferencias del vault.</summary>
public sealed partial class VaultHealthViewModel : ObservableObject
{
    private readonly VaultHealthService _service;
    private readonly VaultService _vaultService;
    private readonly VaultSettingsService _vaultSettingsService;
    private readonly NoteTemplateService? _noteTemplateService;
    private readonly NotificationService? _notificationService;
    private CancellationTokenSource? _analysisCts;

    /// <summary>Abre una nota del informe; lo conecta el shell. Sin él, las filas de nota no ofrecen abrir.</summary>
    public Action<string>? OpenNote { get; set; }

    /// <summary>Muestra un archivo en el gestor de archivos del sistema; sustituible en tests.</summary>
    public Action<string> RevealFile { get; set; } = FolderOpener.RevealFile;

    public ObservableCollection<VaultHealthGroupViewModel> Groups { get; } = [];

    public VaultHealthReport? Report { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAnalyze))]
    private bool _isAnalyzing;

    /// <summary>Clave del último error, para que el mensaje siga al idioma activo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorMessage), nameof(HasError))]
    private string? _errorKey;

    public string ErrorMessage => ErrorKey is { } key ? LocalizationService.Instance[key] : string.Empty;

    [ObservableProperty]
    private int _largeFileThresholdMb;

    [ObservableProperty]
    private bool _ignoreDailyNotes;

    public bool CanAnalyze => !IsAnalyzing && _vaultService.IsVaultConfigured;
    public bool HasReport => Report is not null;
    public bool IsHealthy => Report is { IsHealthy: true };
    public bool HasIssues => Report is { IsHealthy: false };
    public bool HasError => ErrorKey is not null;
    public bool HasLockedSessions => Report is { LockedSessionsSkipped: > 0 };

    public string SummaryLabel => Report is { } report
        ? string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["VaultHealth_Summary"], report.NotesAnalyzed,
            report.FilesAnalyzed, report.GeneratedUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture))
        : string.Empty;

    public string LockedSessionsLabel => Report is { LockedSessionsSkipped: > 0 } report
        ? string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["VaultHealth_LockedSessionsSkipped"], report.LockedSessionsSkipped)
        : string.Empty;

    public VaultHealthViewModel(VaultHealthService service, VaultService vaultService, VaultSettingsService vaultSettingsService,
        NoteTemplateService? noteTemplateService, NotificationService? notificationService)
    {
        _service = service;
        _vaultService = vaultService;
        _vaultSettingsService = vaultSettingsService;
        _noteTemplateService = noteTemplateService;
        _notificationService = notificationService;
        LoadPreferences();
    }

#pragma warning disable MVVMTK0034 // La carga asigna campos sin disparar el guardado.
    private void LoadPreferences()
    {
        _largeFileThresholdMb = _vaultSettingsService.Settings.VaultHealthLargeFileMb;
        _ignoreDailyNotes = _vaultSettingsService.Settings.VaultHealthIgnoreDailyNotes;
        OnPropertyChanged(nameof(LargeFileThresholdMb));
        OnPropertyChanged(nameof(IgnoreDailyNotes));
    }
#pragma warning restore MVVMTK0034

    partial void OnLargeFileThresholdMbChanged(int value)
    {
        var clamped = Math.Clamp(value, 1, VaultSettings.MaxVaultHealthLargeFileMb);
        if (clamped != value)
        {
            LargeFileThresholdMb = clamped;
            return;
        }
        _vaultSettingsService.Settings.VaultHealthLargeFileMb = value;
        TrySaveSettings();
    }

    partial void OnIgnoreDailyNotesChanged(bool value)
    {
        _vaultSettingsService.Settings.VaultHealthIgnoreDailyNotes = value;
        TrySaveSettings();
    }

    private void TrySaveSettings()
    {
        try { _vaultSettingsService.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException or InvalidOperationException)
        {
            LogService.Warning("No se pudieron guardar las preferencias de salud del vault", ex);
        }
    }

    /// <summary>Al abrir otro vault, el informe anterior ya no vale y las preferencias son las del nuevo.</summary>
    public void ReloadForVault()
    {
        _analysisCts?.Cancel();
        IsAnalyzing = false;
        ApplyReport(null);
        ErrorKey = null;
        LoadPreferences();
        OnPropertyChanged(nameof(CanAnalyze));
    }

    [RelayCommand]
    public async Task AnalyzeAsync()
    {
        if (!_vaultService.IsVaultConfigured) return;
        _analysisCts?.Cancel();
        _analysisCts?.Dispose();
        var cts = new CancellationTokenSource();
        _analysisCts = cts;
        IsAnalyzing = true;
        ErrorKey = null;
        try
        {
            var options = new VaultHealthOptions(VaultHealthOptions.MegabytesToBytes(LargeFileThresholdMb), IgnoreDailyNotes,
                _noteTemplateService?.FindTemplate(_vaultSettingsService.Settings.DailyNoteTemplate));
            var report = await Task.Run(() => _service.Analyze(options, cts.Token), cts.Token);
            if (cts.IsCancellationRequested) return;
            ApplyReport(report);
        }
        catch (OperationCanceledException)
        {
            // Otro análisis o un cambio de vault decide el estado.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or VaultUnavailableException)
        {
            LogService.Warning("No se pudo analizar la salud del vault", ex);
            ErrorKey = "VaultHealth_Error";
        }
        finally
        {
            if (ReferenceEquals(_analysisCts, cts)) IsAnalyzing = false;
        }
    }

    private void ApplyReport(VaultHealthReport? report)
    {
        Report = report;
        Groups.Clear();
        if (report is not null)
        {
            foreach (var kind in Enum.GetValues<VaultHealthIssueKind>())
            {
                var items = report.Of(kind).ToList();
                if (items.Count == 0) continue;
                var group = new VaultHealthGroupViewModel(kind, MoveGroupToTrash);
                foreach (var issue in items) group.Add(new VaultHealthIssueViewModel(issue, _vaultService.VaultPath, OpenIssue));
                Groups.Add(group);
            }
        }
        OnPropertyChanged(nameof(Report));
        OnPropertyChanged(nameof(HasReport));
        OnPropertyChanged(nameof(IsHealthy));
        OnPropertyChanged(nameof(HasIssues));
        OnPropertyChanged(nameof(HasLockedSessions));
        OnPropertyChanged(nameof(SummaryLabel));
        OnPropertyChanged(nameof(LockedSessionsLabel));
    }

    /// <summary>Mueve lo seleccionado del grupo a la papelera y vuelve a analizar, para que el informe enseñe
    /// el estado real. El resultado se anuncia con lo movido, lo omitido y lo fallido.</summary>
    private async void MoveGroupToTrash(VaultHealthGroupViewModel group) => await MoveToTrashAsync(group);

    internal async Task MoveToTrashAsync(VaultHealthGroupViewModel group)
    {
        var selected = group.Items.Where(i => i.IsSelected).Select(i => i.Issue).ToList();
        if (selected.Count == 0) return;
        var result = _service.MoveToTrash(selected);
        _notificationService?.PushLocalized(
            LocalizedTextFormatter.Format("VaultHealth_Notify_Moved_Title"),
            LocalizedTextFormatter.Format("VaultHealth_Notify_Moved_Message", result.Moved, result.Skipped, result.Failed),
            result.Failed > 0 ? NotificationSeverity.Warning : NotificationSeverity.Success);
        await AnalyzeAsync();
    }

    internal void OpenIssue(VaultHealthIssueViewModel? item)
    {
        if (item is null || !File.Exists(item.Issue.Path)) return;
        if (item.Issue.IsNote && OpenNote is { } open) open(item.Issue.Path);
        else RevealFile(item.Issue.Path);
    }

    [RelayCommand]
    private void ExportReport()
    {
        if (Report is not { } report) return;
        try
        {
            var note = _service.ExportReport(report);
            _notificationService?.PushLocalized(
                LocalizedTextFormatter.Format("VaultHealth_Notify_Exported_Title"),
                LocalizedTextFormatter.Format("VaultHealth_Notify_Exported_Message", note.Title),
                NotificationSeverity.Success);
            OpenNote?.Invoke(note.FullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or VaultUnavailableException)
        {
            LogService.Warning("No se pudo exportar el informe de salud del vault", ex);
            ErrorKey = "VaultHealth_ExportError";
        }
    }

    public void RefreshLocalizedLabels()
    {
        OnPropertyChanged(nameof(SummaryLabel));
        OnPropertyChanged(nameof(LockedSessionsLabel));
        foreach (var group in Groups) group.RefreshLocalizedLabels();
        OnPropertyChanged(nameof(ErrorMessage));
    }
}
