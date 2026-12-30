using System;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Estado visible del guardado, guardado explícito, vista de lectura y protección de notas que
/// no se pueden reescribir sin pérdida. Ver <c>.docs/project-info/editor-markdown.md</c>.</summary>
public sealed partial class EditorViewModel
{
    /// <summary>Esperas entre reintentos tras un fallo de escritura. Un fallo persistente (archivo de solo
    /// lectura, disco lleno) reintentaba cada 600 ms y publicaba una notificación en cada intento.</summary>
    private static readonly TimeSpan[] SaveRetryDelays =
    [
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(30)
    ];

    private int _saveFailureStreak;

    public bool IsClosed { get; private set; }
    public int LastSelectionStart { get; set; }
    public int LastSelectionLength { get; set; }
    public double LastHorizontalOffset { get; set; }
    public double LastVerticalOffset { get; set; }

    /// <summary>Fuente literal: desactiva únicamente la representación visual, sin transformar texto.</summary>
    [ObservableProperty]
    private bool _isSourceMode;

    [RelayCommand]
    private void ToggleSourceMode() => IsSourceMode = !IsSourceMode;

    /// <summary>El último intento de escritura falló y el texto sigue pendiente. Se limpia solo cuando una
    /// escritura posterior se confirma en disco.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSavedIcon))]
    [NotifyPropertyChangedFor(nameof(ShowPendingIcon))]
    private bool _hasSaveError;

    /// <summary>Motivo traducido del último fallo de escritura, para la descripción del indicador.</summary>
    [ObservableProperty]
    private string _saveErrorReason = string.Empty;

    /// <summary>Texto descriptivo del indicador de guardado: el estado y, si falló, el motivo.</summary>
    public string SaveStatusTooltip => HasSaveError
        ? string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Editor_SaveStatus_FailedTooltip"], SaveErrorReason)
        : SaveStatus;

    partial void OnSaveStatusChanged(string value) => OnPropertyChanged(nameof(SaveStatusTooltip));
    partial void OnSaveErrorReasonChanged(string value) => OnPropertyChanged(nameof(SaveStatusTooltip));

    /// <summary>Punto de «sin guardar»: hay cambios pendientes y no hay un error que mostrar en su lugar.</summary>
    public bool ShowPendingIcon => IsDirty && !HasSaveError;

    /// <summary>La pestaña se abrió sobre un archivo cuya codificación no se puede volver a escribir sin
    /// pérdida (<see cref="NoteTextEncoding.Legacy"/>). Se muestra en solo lectura y nunca se guarda.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditorReadOnly))]
    [NotifyPropertyChangedFor(nameof(CanToggleReadingMode))]
    private bool _isEncodingProtected;

    /// <summary>Vista de lectura: el mismo documento y renderizador, sin revelar marcadores ni admitir
    /// escritura. Es por pestaña y no se guarda: al cambiar de modo no se escribe nada en disco.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditorReadOnly))]
    [NotifyPropertyChangedFor(nameof(ReadingModeToggleIcon))]
    private bool _isReadingMode;

    /// <summary>El editor no admite cambios: vista de lectura o codificación protegida.</summary>
    public bool IsEditorReadOnly => IsReadingMode || IsEncodingProtected;

    /// <summary>Una nota protegida por su codificación no puede salir del modo de solo lectura.</summary>
    public bool CanToggleReadingMode => !IsEncodingProtected;

    public Material.Icons.MaterialIconKind ReadingModeToggleIcon => IsReadingMode
        ? Material.Icons.MaterialIconKind.PencilOutline
        : Material.Icons.MaterialIconKind.BookOpenPageVariantOutline;

    [RelayCommand]
    private void ToggleReadingMode()
    {
        if (IsEncodingProtected) return;
        // Lo pendiente se escribe antes de pasar a lectura: el modo no debe dejar un cambio sin guardar
        // esperando a una tecla que ya no se puede pulsar.
        if (!IsReadingMode) FlushPendingSave();
        IsReadingMode = !IsReadingMode;
    }

    /// <summary>Guardado explícito (Ctrl+S por defecto). Escribe lo pendiente sin esperar al debounce y,
    /// con un conflicto externo abierto, vuelve a mostrar el diálogo: guardar encima sería justo la
    /// sobrescritura silenciosa que la pausa evita.</summary>
    [RelayCommand]
    private void SaveNow()
    {
        if (IsAutosavePaused)
        {
            ReopenExternalConflictCommand.Execute(null);
            return;
        }
        if (IsEncodingProtected) return;

        if (HasSaveError && _pendingText is { } pending)
        {
            _saveTimer.Stop();
            Save(pending);
            return;
        }
        FlushPendingSave();
    }

    /// <summary>Comprueba la codificación de la nota abierta; se llama al abrir la pestaña y al aceptar
    /// una versión de disco que pudo cambiarla.</summary>
    private void RefreshEncodingProtection()
    {
        IsEncodingProtected = _vaultService.GetNoteEncoding(Note.FullPath) == NoteTextEncoding.Legacy;
    }

    /// <summary>Recalcula la etiqueta del indicador a partir del estado conocido.</summary>
    private void UpdateSaveStatus()
    {
        SaveStatus = HasSaveError
            ? LocalizationService.Instance["Editor_SaveStatus_Failed"]
            : IsDirty
                ? LocalizationService.Instance["Editor_SaveStatus_Unsaved"]
                : FormatSaveStatus(_lastSavedUtc);
        OnPropertyChanged(nameof(ShowPendingIcon));
    }

    /// <summary>Registra un fallo de escritura: avisa una sola vez por racha y reintenta con esperas
    /// crecientes, conservando el texto pendiente.</summary>
    private void RegisterSaveFailure(Exception ex)
    {
        var reason = VaultFailureReasons.DescribeLocalized(ex);
        var reasonText = LocalizedTextFormatter.Resolve(reason);
        var isNewReason = !HasSaveError || !string.Equals(SaveErrorReason, reasonText, StringComparison.Ordinal);
        if (isNewReason)
        {
            LogService.Error($"No se pudo guardar la nota '{Note.FullPath}'", ex);
            _notificationService?.PushLocalized(
                LocalizedTextFormatter.Format("Notification_NoteSaveFailed_Title"),
                LocalizedTextFormatter.Format("Notification_NoteSaveFailed_Message", Title, reason),
                NotificationSeverity.Error);
        }

        SaveErrorReason = reasonText;
        HasSaveError = true;
        UpdateSaveStatus();

        _saveTimer.Stop();
        _saveTimer.Interval = SaveRetryDelays[Math.Min(_saveFailureStreak, SaveRetryDelays.Length - 1)];
        _saveFailureStreak++;
        _saveTimer.Start();
    }

    /// <summary>Una escritura se confirmó en disco: vuelve el debounce normal y desaparece el error.</summary>
    private void ClearSaveFailure()
    {
        _saveFailureStreak = 0;
        _saveTimer.Interval = SaveDebounceDelay;
        HasSaveError = false;
        SaveErrorReason = string.Empty;
    }

    /// <summary>«Guardar la mía como copia»: escribe el texto del editor en una nota nueva junto a la
    /// original —nunca sobre otra existente— y la pestaña pasa a mostrar la versión de disco. Ninguna
    /// de las dos versiones se pierde y no hace falta buscar la propia en el historial.</summary>
    [RelayCommand]
    private void SaveMineAsCopy()
    {
        if (_conflicting is not { } theirs) return;

        NoteFile copy;
        try
        {
            var stamp = DateTime.Now.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture);
            var copyTitle = $"{Title} ({LocalizationService.Instance["Editor_External_Conflict_CopySuffix"]} {stamp})";
            copy = _vaultService.CreateNote(copyTitle, Path.GetDirectoryName(Note.FullPath), Document.Text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            LogService.Error($"No se pudo guardar la copia en conflicto de '{Note.FullPath}'", ex);
            _notificationService?.PushLocalized(
                LocalizedTextFormatter.Format("Notification_NoteSaveFailed_Title"),
                LocalizedTextFormatter.Format("Notification_NoteSaveFailed_Message", Title, VaultFailureReasons.DescribeLocalized(ex)),
                NotificationSeverity.Error);
            return;
        }

        var caret = LastCaretOffset;
        ResolveConflict();
        ApplyExternalContent(theirs);
        RequestCaretAt(Math.Min(caret, Document.TextLength));
        _onChanged();

        _notificationService?.PushLocalized(
            LocalizedTextFormatter.Format("Notification_NoteConflictSavedCopy_Title"),
            LocalizedTextFormatter.Format("Notification_NoteConflictSavedCopy_Message", Title,
                Path.GetFileNameWithoutExtension(copy.FullPath)),
            NotificationSeverity.Success);
    }
}
