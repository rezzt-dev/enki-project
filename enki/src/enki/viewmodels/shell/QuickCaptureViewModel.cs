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
using Material.Icons;

namespace enki.ViewModels;

public sealed record QuickCaptureDestinationOption(QuickCaptureDestination Value, string Label);
public sealed record QuickCaptureColumnOption(string Id, string Title);

/// <summary>Estado duradero de la captura rápida, compartido por sus dos superficies: la mini-ventana
/// global (<c>QuickCaptureWindow</c>, atajo del sistema) y el popup del botón de bandeja de entrada de la
/// barra de título (<c>MainWindow.axaml</c>). Ninguna de las dos es dueña del borrador — esta instancia
/// permanece viva en la composición del shell, así que Esc lo conserva y lo escrito en una puerta sigue
/// ahí al abrir la otra.</summary>
public sealed partial class QuickCaptureViewModel : ViewModelBase
{
    private readonly QuickCaptureService _captureService;
    private readonly VaultService _vaultService;
    private readonly KanbanService _kanbanService;
    private readonly VaultSettingsService _vaultSettingsService;
    private readonly SettingsService _settingsService;
    private readonly NotificationService _notificationService;
    private readonly Action<QuickCaptureResult>? _onCaptured;
    private readonly HashSet<string> _ignoredKeys = new(StringComparer.Ordinal);

    /// <summary>Reloj del intérprete; los tests lo fijan para no depender de la fecha real.</summary>
    internal Func<DateTime> Clock { get; set; } = () => DateTime.Now;

    public event Action? CloseRequested;

    public ObservableCollection<QuickCaptureDestinationOption> Destinations { get; } = [];
    public ObservableCollection<KanbanBoard> KanbanBoards { get; } = [];
    [ObservableProperty] private KanbanBoard? _selectedKanbanBoard;
    public bool ShowKanbanBoards => IsKanbanDestination && KanbanBoards.Count > 1;
    private bool _reloadingDestinations;
    partial void OnSelectedKanbanBoardChanged(KanbanBoard? value)
    {
        if (_reloadingDestinations) return;
        LoadKanbanColumns(null);
    }
    private void LoadKanbanColumns(string? preferredId)
    {
        KanbanColumns.Clear();
        if (SelectedKanbanBoard is not { } board) { SelectedKanbanColumn = null; return; }
        foreach (var column in board.Columns) KanbanColumns.Add(new(column.Id, column.Title));
        SelectedKanbanColumn = KanbanColumns.FirstOrDefault(c => c.Id == preferredId)
            ?? KanbanColumns.FirstOrDefault(c => board.Columns.Any(column => column.Id == c.Id && column.Role == CoreColumnRole.Backlog))
            ?? KanbanColumns.FirstOrDefault();
    }
    public void CloseForVaultChange()
    {
        Draft = string.Empty;
        IsOpen = false;
        SelectedDestination = null;
        SelectedKanbanColumn = null;
        _reloadingDestinations = true;
        SelectedKanbanBoard = null;
        _reloadingDestinations = false;
    }

    public ObservableCollection<QuickCaptureColumnOption> KanbanColumns { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private string _draft = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKanbanDestination))]
    [NotifyPropertyChangedFor(nameof(IsReminderDestination))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private QuickCaptureDestinationOption? _selectedDestination;

    /// <summary>Tipos que se interpretan (FC-03), según Ajustes › General › Captura rápida.</summary>
    private CaptureParseKinds _parseKinds;

    /// <summary>Destino elegido sustituido por el primero porque ya no se ofrece (el recordatorio con las
    /// fechas apagadas). La preferencia guardada no se toca: vuelve sola al reactivarlas.</summary>
    private bool _destinationIsFallback;
    private bool _applyingDestinationFallback;

    /// <summary>Si el intérprete está activo para al menos un tipo de elemento.</summary>
    public bool ParseNaturalLanguage => _parseKinds != CaptureParseKinds.None;

    /// <summary>El destino «recordatorio» solo existe si se pueden crear recordatorios y se entienden
    /// fechas: sin fecha no habría cuándo avisar.</summary>
    public bool OffersReminderDestination =>
        _captureService.SupportsReminders && _parseKinds.HasFlag(CaptureParseKinds.Dates);

    /// <summary>Lo entendido en el borrador actual, ya con los elementos ignorados fuera.</summary>
    [ObservableProperty]
    private CaptureParseResult _preview = CaptureParseResult.Plain(string.Empty);

    public ObservableCollection<QuickCapturePreviewChip> PreviewChips { get; } = [];

    public bool HasPreviewChips => ParseNaturalLanguage && PreviewChips.Count > 0;

    /// <summary>Si la vista previa tiene algo que enseñar; si no, se oculta entera y no deja hueco.</summary>
    public bool HasPreviewContent => HasPreviewChips || ShowReminderNeedsDate || ShowReminderDropsDetails;

    /// <summary>Título con el que se guardará, solo cuando difiere de lo escrito.</summary>
    public string PreviewTitleLabel => string.Format(CultureInfo.CurrentCulture,
        LocalizationService.Instance["QuickCapture_Preview_Title"], Preview.Title);

    public bool IsReminderDestination => SelectedDestination?.Value == QuickCaptureDestination.Reminder;

    /// <summary>Un recordatorio necesita una fecha entendida; sin ella se explica qué escribir y no se
    /// deja guardar.</summary>
    public bool ShowReminderNeedsDate => IsReminderDestination && !string.IsNullOrWhiteSpace(Draft) &&
                                         (!ParseNaturalLanguage || Preview.Date is null);

    /// <summary>Los recordatorios no tienen etiquetas ni prioridad: se avisa en vez de descartarlas en silencio.</summary>
    public bool ShowReminderDropsDetails => IsReminderDestination && ParseNaturalLanguage &&
                                            (Preview.Tags.Count > 0 || Preview.Priority is not null);

    [ObservableProperty]
    private QuickCaptureColumnOption? _selectedKanbanColumn;

    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>Estado del popup de la bandeja de entrada de la barra de título (MainWindow.axaml). Vive
    /// aquí, junto al borrador, y no en un viewmodel aparte: el popup y la mini-ventana global son dos
    /// puertas a la misma captura, así que lo que se escriba en una sigue ahí al abrir la otra.</summary>
    [ObservableProperty]
    private bool _isOpen;

    public bool IsKanbanDestination => SelectedDestination?.Value == QuickCaptureDestination.KanbanCard;
    public double UiZoomScale => _vaultSettingsService.Settings.UiZoomPercent / 100.0;

    public QuickCaptureViewModel(QuickCaptureService captureService, VaultService vaultService,
        KanbanService kanbanService, VaultSettingsService vaultSettingsService, SettingsService settingsService,
        NotificationService notificationService, Action<QuickCaptureResult>? onCaptured = null)
    {
        _captureService = captureService;
        _vaultService = vaultService;
        _kanbanService = kanbanService;
        _vaultSettingsService = vaultSettingsService;
        _settingsService = settingsService;
        _notificationService = notificationService;
        _onCaptured = onCaptured;
        _parseKinds = ReadParseKinds(settingsService.Settings);
        // Cambiar las preferencias en Ajustes con el popup abierto se refleja al momento. Esta instancia vive
        // tanto como la composición del shell, igual que el servicio, así que no hace falta desuscribirse.
        settingsService.SettingsChanged += ApplyParsePreferences;
        RefreshLocalizedLabels();
        ReloadDestinations();
    }

    public void PrepareToShow()
    {
        ErrorMessage = null;
        ApplyParsePreferences();
        ReloadDestinations();
        RefreshPreview();
        OnPropertyChanged(nameof(UiZoomScale));
    }

    internal static CaptureParseKinds ReadParseKinds(AppSettings settings)
    {
        if (!settings.QuickCaptureNaturalLanguageEnabled) return CaptureParseKinds.None;
        var kinds = CaptureParseKinds.None;
        if (settings.QuickCaptureParseDates) kinds |= CaptureParseKinds.Dates;
        if (settings.QuickCaptureParsePriority) kinds |= CaptureParseKinds.Priority;
        if (settings.QuickCaptureParseTags) kinds |= CaptureParseKinds.Tags;
        return kinds;
    }

    /// <summary>Relee las preferencias del intérprete. Solo actúa si cambiaron: <c>SettingsChanged</c> salta
    /// con cualquier guardado de ajustes. Lo ya escrito en el borrador se conserva y se vuelve a interpretar.</summary>
    private void ApplyParsePreferences()
    {
        var kinds = ReadParseKinds(_settingsService.Settings);
        if (kinds == _parseKinds) return;
        var offeredReminder = OffersReminderDestination;
        _parseKinds = kinds;
        _ignoredKeys.Clear();
        OnPropertyChanged(nameof(ParseNaturalLanguage));
        OnPropertyChanged(nameof(OffersReminderDestination));
        if (offeredReminder != OffersReminderDestination) RefreshLocalizedLabels();
        else RefreshPreview();
    }

    public void RefreshLocalizedLabels()
    {
        // Tras una sustitución se vuelve a intentar con la preferencia guardada, no con la sustituta.
        var selected = !_destinationIsFallback && SelectedDestination is { } current
            ? current.Value
            : _vaultSettingsService.Settings.QuickCaptureDestination;
        Destinations.Clear();
        Destinations.Add(new(QuickCaptureDestination.InboxNote, LocalizationService.Instance["QuickCapture_Destination_Inbox"]));
        Destinations.Add(new(QuickCaptureDestination.KanbanCard, LocalizationService.Instance["QuickCapture_Destination_Kanban"]));
        if (OffersReminderDestination)
            Destinations.Add(new(QuickCaptureDestination.Reminder, LocalizationService.Instance["QuickCapture_Destination_Reminder"]));
        var match = Destinations.FirstOrDefault(option => option.Value == selected);
        _applyingDestinationFallback = match is null;
        try { SelectedDestination = match ?? Destinations[0]; }
        finally { _applyingDestinationFallback = false; }
        _destinationIsFallback = match is null;
        RefreshPreview();
    }

    /// <summary>Reconstruye columnas después de abrir/cambiar de vault y conserva la elegida cuando siga
    /// existiendo. Una preferencia obsoleta presenta el predeterminado antes del siguiente envío.</summary>
    public void ReloadDestinations()
    {
        var preferredId = SelectedKanbanColumn?.Id ?? _vaultSettingsService.Settings.QuickCaptureKanbanColumnId;
        var boardId = SelectedKanbanBoard?.Id ?? _vaultSettingsService.Settings.QuickCaptureKanbanBoardId;
        _reloadingDestinations = true;
        KanbanBoards.Clear();
        foreach (var board in _kanbanService.Boards) KanbanBoards.Add(board);
        SelectedKanbanBoard = KanbanBoards.FirstOrDefault(b => b.Id == boardId)
            ?? KanbanBoards.FirstOrDefault(b => b.Columns.Any(c => c.Id == preferredId)) ?? _kanbanService.DefaultBoard;
        _reloadingDestinations = false;
        LoadKanbanColumns(preferredId);
        OnPropertyChanged(nameof(ShowKanbanBoards));
    }

    partial void OnDraftChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) _ignoredKeys.Clear();
        RefreshPreview();
    }

    /// <summary>Ignora un elemento entendido (su texto vuelve al título) o lo vuelve a aplicar.</summary>
    [RelayCommand]
    private void TogglePreviewChip(QuickCapturePreviewChip? chip)
    {
        if (chip is null) return;
        if (!_ignoredKeys.Remove(chip.Key)) _ignoredKeys.Add(chip.Key);
        RefreshPreview();
    }

    /// <summary>Vuelve a interpretar el borrador. Barato: solo mira la primera línea.</summary>
    private void RefreshPreview()
    {
        Preview = ParseNaturalLanguage
            ? NaturalLanguageCaptureParser.Parse(Draft, Clock(), CultureInfo.CurrentCulture, _ignoredKeys, _parseKinds)
            : CaptureParseResult.Plain(Draft);
        PreviewChips.Clear();
        if (ParseNaturalLanguage)
            foreach (var token in Preview.Tokens) PreviewChips.Add(BuildChip(token));
        OnPropertyChanged(nameof(HasPreviewChips));
        OnPropertyChanged(nameof(PreviewTitleLabel));
        OnPropertyChanged(nameof(ShowReminderNeedsDate));
        OnPropertyChanged(nameof(ShowReminderDropsDetails));
        OnPropertyChanged(nameof(HasPreviewContent));
        SubmitCommand.NotifyCanExecuteChanged();
    }

    private QuickCapturePreviewChip BuildChip(CaptureToken token)
    {
        var ignored = _ignoredKeys.Contains(token.Key);
        var culture = CultureInfo.CurrentCulture;
        var loc = LocalizationService.Instance;
        // Un elemento ignorado se enseña con el texto tal cual se escribió; uno aplicado, con lo entendido.
        var label = ignored ? token.Text : token.Kind switch
        {
            CaptureTokenKind.Date when Preview.Date is { } date => FormatDate(date, culture),
            CaptureTokenKind.Time when Preview.Time is { } time => Preview.Tokens.Any(t => t.Kind == CaptureTokenKind.Date && !_ignoredKeys.Contains(t.Key))
                ? time.ToString("t", culture)
                : string.Format(culture, loc["QuickCapture_Preview_TimeWithDate"], time.ToString("t", culture),
                    Preview.Date is { } resolved ? FormatDate(resolved, culture) : string.Empty),
            CaptureTokenKind.Priority when Preview.Priority is { } priority => loc["Kanban_Priority_" + priority],
            _ => token.Text
        };
        var icon = token.Kind switch
        {
            CaptureTokenKind.Date => MaterialIconKind.CalendarOutline,
            CaptureTokenKind.Time => MaterialIconKind.ClockOutline,
            CaptureTokenKind.Priority => MaterialIconKind.FlagOutline,
            _ => MaterialIconKind.TagOutline
        };
        return new QuickCapturePreviewChip(token.Key, icon, label, ignored);
    }

    private string FormatDate(DateOnly date, CultureInfo culture)
    {
        var today = DateOnly.FromDateTime(Clock());
        var loc = LocalizationService.Instance;
        var formatted = date.ToString(date.Year == today.Year ? "ddd d MMM" : "ddd d MMM yyyy", culture);
        if (date == today) return string.Format(culture, loc["QuickCapture_Preview_Today"], formatted);
        if (date == today.AddDays(1)) return string.Format(culture, loc["QuickCapture_Preview_Tomorrow"], formatted);
        return formatted;
    }

    partial void OnSelectedDestinationChanged(QuickCaptureDestinationOption? value)
    {
        OnPropertyChanged(nameof(ShowKanbanBoards));
        OnPropertyChanged(nameof(ShowReminderNeedsDate));
        OnPropertyChanged(nameof(ShowReminderDropsDetails));
        OnPropertyChanged(nameof(HasPreviewContent));
        if (value is null || _applyingDestinationFallback || !_vaultService.IsVaultConfigured) return;
        _destinationIsFallback = false;
        _vaultSettingsService.Settings.QuickCaptureDestination = value.Value;
        _vaultSettingsService.Save();
    }

    partial void OnSelectedKanbanColumnChanged(QuickCaptureColumnOption? value)
    {
        if (value is null || !_vaultService.IsVaultConfigured) return;
        _vaultSettingsService.Settings.QuickCaptureKanbanColumnId = value.Id;
        _vaultSettingsService.Settings.QuickCaptureKanbanBoardId = _kanbanService.Boards.First(b => b.Columns.Any(c => c.Id == value.Id)).Id;
        _vaultSettingsService.Save();
    }

    /// <summary>Abre/cierra el popup de la barra de título. Al abrir repite la misma preparación que la
    /// mini-ventana (<see cref="PrepareToShow"/>), porque el vault o las columnas del tablero pueden haber
    /// cambiado desde la última vez.</summary>
    [RelayCommand]
    private void Toggle()
    {
        if (!IsOpen) PrepareToShow();
        IsOpen = !IsOpen;
    }

    private bool CanSubmit() => !string.IsNullOrWhiteSpace(Draft) && !ShowReminderNeedsDate;

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private void Submit()
    {
        ErrorMessage = null;
        if (!_vaultService.IsVaultConfigured)
        {
            ErrorMessage = LocalizationService.Instance["QuickCapture_Error_NoVault"];
            return;
        }

        try
        {
            if (IsKanbanDestination && (SelectedKanbanColumn is null || SelectedKanbanBoard is null ||
                !_kanbanService.Boards.Any(b => b.Id == SelectedKanbanBoard.Id && b.Columns.Any(c => c.Id == SelectedKanbanColumn.Id))))
                throw new InvalidOperationException("El destino ha cambiado.");
            var result = _captureService.Capture(Draft,
                SelectedDestination?.Value ?? QuickCaptureDestination.InboxNote,
                SelectedKanbanColumn?.Id,
                SelectedKanbanBoard?.Id,
                ParseNaturalLanguage ? Preview : null);
            _ignoredKeys.Clear();
            Draft = string.Empty;
            Announce(result);
            IsOpen = false;
            CloseRequested?.Invoke();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or VaultUnavailableException
                                       or SessionLockedException or InvalidOperationException or ArgumentException)
        {
            if (ex is ArgumentException)
            {
                ErrorMessage = LocalizationService.Instance["QuickCapture_Reminder_NeedsDate"];
            }
            else if (ex is InvalidOperationException)
            {
                LogService.Warning("No se pudo guardar la captura rápida", ex);
                ErrorMessage = LocalizationService.Instance["QuickCapture_Error_NoKanbanColumn"];
            }
            else
            {
                var reason = LocalizedTextFormatter.Resolve(VaultFailureReasons.DescribeLocalized(ex));
                ErrorMessage = string.Format(System.Globalization.CultureInfo.CurrentCulture,
                    LocalizationService.Instance["QuickCapture_Error_SaveFailed"], reason);
            }
        }
    }

    private void Announce(QuickCaptureResult result)
    {
        _notificationService.PushLocalized(
            LocalizedTextFormatter.Format("Notification_QuickCaptureSaved_Title"),
            LocalizedTextFormatter.Format(result.Destination switch
            {
                QuickCaptureDestination.InboxNote => "Notification_QuickCaptureSaved_Note",
                QuickCaptureDestination.Reminder => "Notification_QuickCaptureSaved_Reminder",
                _ => "Notification_QuickCaptureSaved_Card"
            }, result.Title), NotificationSeverity.Success);
        _onCaptured?.Invoke(result);
    }

    /// <summary>Guarda una captura que llega de fuera de la interfaz —<c>enki --capture "texto"</c>, ver
    /// <see cref="CommandLineOptions"/>— en el destino que el usuario eligió la última vez (nota de la
    /// bandeja o tarjeta). No toca el borrador ni abre ninguna superficie: el borrador del popup sigue donde
    /// estaba. Si la columna recordada ya no existe, usa el tablero y la columna por defecto en vez de
    /// perder la idea. Devuelve si quedó guardada; el motivo de un fallo se registra y se avisa.</summary>
    public bool TryCaptureExternal(string text)
    {
        if (!_vaultService.IsVaultConfigured)
        {
            PushExternalFailure("QuickCapture_Error_NoVault");
            return false;
        }

        try
        {
            var settings = _vaultSettingsService.Settings;
            // Sin vista previa no se interpreta ninguna fecha, así que un recordatorio no tendría cuándo
            // avisar: la idea va a Inbox en vez de perderse.
            var destination = settings.QuickCaptureDestination == QuickCaptureDestination.Reminder
                ? QuickCaptureDestination.InboxNote
                : settings.QuickCaptureDestination;
            var board = _kanbanService.Boards.FirstOrDefault(b => b.Id == settings.QuickCaptureKanbanBoardId);
            var column = board?.Columns.FirstOrDefault(c => c.Id == settings.QuickCaptureKanbanColumnId);
            var result = column is null
                ? _captureService.Capture(text, destination)
                : _captureService.Capture(text, destination, column.Id, board!.Id);
            Announce(result);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or VaultUnavailableException
                                       or SessionLockedException or InvalidOperationException or ArgumentException)
        {
            LogService.Warning("No se pudo guardar la captura recibida por la línea de comandos", ex);
            PushExternalFailure("Notification_CommandLineCaptureFailed_Message");
            return false;
        }
    }

    private void PushExternalFailure(string messageKey) =>
        _notificationService.PushLocalized(
            LocalizedTextFormatter.Format("Notification_CommandLineCaptureFailed_Title"),
            LocalizedTextFormatter.Format(messageKey), NotificationSeverity.Error);

    [RelayCommand]
    private void Cancel()
    {
        IsOpen = false;
        CloseRequested?.Invoke();
    }
}
