using System;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Ajustes › Editor: tamaño de fuente, ancho y alineación de columna, barra de desplazamiento,
/// tamaño de tabulación, numeración de líneas, ajuste de línea, panel lateral y fuente del editor de notas —
/// split out of <c>SettingsViewModel.cs</c> so every editor-specific property/handler lives together instead
/// of interleaved with Apariencia/Notificaciones/Calendario. Still the very same
/// <see cref="SettingsViewModel"/> class — partial types share every field/property regardless of which
/// file declares them — so no behavior change.</summary>
public sealed partial class SettingsViewModel
{
    [ObservableProperty]
    private double _editorFontSize;

    public string EditorFontSizeLabel =>
        string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Settings_Editor_FontSize_Unit"], (int)EditorFontSize);

    [ObservableProperty]
    private double _editorColumnWidth;

    public string EditorColumnWidthLabel =>
        string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Settings_Editor_ColumnWidth_Unit"], (int)EditorColumnWidth);

    [ObservableProperty]
    private bool _isColumnLeftAligned;

    [ObservableProperty]
    private bool _editorShowScrollbar;

    /// <summary>Corrector ortográfico del editor (MED-05).</summary>
    [ObservableProperty]
    private bool _editorSpellCheckEnabled;

    /// <summary>Qué diccionario usa el corrector para el idioma actual, o cómo añadir uno.</summary>
#pragma warning disable CA1822 // Se enlaza desde XAML: tiene que ser un miembro de instancia.
    public string SpellCheckStatus
    {
        get
        {
            var culture = LocalizationService.Instance.CurrentCulture;
            var path = SpellCheckService.Shared.FindDictionary(culture);
            return path is null
                ? string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Settings_Editor_SpellCheck_Missing"],
                    culture.Name, SpellCheckService.UserDirectory)
                : string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Settings_Editor_SpellCheck_Active"],
                    Path.GetFileNameWithoutExtension(path));
        }
    }

#pragma warning restore CA1822

    [RelayCommand]
#pragma warning disable CA1822
    private void OpenSpellCheckFolder()
    {
        try
        {
            Directory.CreateDirectory(SpellCheckService.UserDirectory);
            FolderOpener.Open(SpellCheckService.UserDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Warning("No se pudo abrir la carpeta de diccionarios", ex);
        }
    }
#pragma warning restore CA1822

    partial void OnEditorSpellCheckEnabledChanged(bool value)
    {
        _settingsService.Settings.EditorSpellCheckEnabled = value;
        _settingsService.Save();
        EditorPreferences.SpellCheckEnabled = value;
    }

    /// <summary>Tamaño de tabulación (docs/ajustes-docs/04-editor-y-notificaciones.md §1) — cuántos
    /// espacios inserta una pulsación de Tab en el editor de notas.</summary>
    [ObservableProperty]
    private double _editorTabSize;

    public string EditorTabSizeLabel => ((int)EditorTabSize).ToString(CultureInfo.CurrentCulture);

    [ObservableProperty]
    private bool _editorLineNumbers;

    [ObservableProperty]
    private bool _editorWordWrap;

    /// <summary>Ajustes › Editor › "Alineación del texto": justificado (por defecto) o en bandera. Es la
    /// cara visible de <see cref="EditorPreferences.JustifyParagraphs"/>, que hasta ahora solo se podía
    /// cambiar desde el código — ver <see cref="Views.Editor.Markdown.MarkdownJustification"/> para qué
    /// bloques abarca y qué hace exactamente con cada fila.</summary>
    [ObservableProperty]
    private bool _editorJustifyText;

    /// <summary>Ajustes › Editor › "Cerrar paréntesis y comillas" — ver
    /// <see cref="EditorPreferences.AutoPairs"/>.</summary>
    [ObservableProperty]
    private bool _editorAutoPairs;

    /// <summary>Ajustes › Editor › "Vigilar cambios externos en el vault" — ver
    /// <see cref="Models.AppSettings.VaultWatchExternalChanges"/>. No hay espejo en
    /// <see cref="EditorPreferences"/> porque quien lo consume no es la vista del editor sino
    /// <see cref="VaultChangeWatcher"/>, que lo lee del propio <see cref="SettingsService"/> al reaccionar
    /// a <see cref="SettingsService.SettingsChanged"/>.</summary>
    [ObservableProperty]
    private bool _vaultWatchExternalChanges;

    /// <summary>Ajustes › Editor › "Recargar automáticamente si no hay cambios locales" — ver
    /// <see cref="Models.AppSettings.VaultAutoReloadExternalChanges"/>. Solo tiene sentido con la
    /// vigilancia encendida, de ahí <see cref="CanAutoReloadExternalChanges"/>.</summary>
    [ObservableProperty]
    private bool _vaultAutoReloadExternalChanges;

    /// <summary>Si el interruptor de recarga automática está operativo: sin vigilancia no hay nada que
    /// recargar automáticamente, así que se muestra apagado en gris en vez de ofrecer una elección que no
    /// haría nada.</summary>
    public bool CanAutoReloadExternalChanges => VaultWatchExternalChanges;

    /// <summary>Ajustes › Editor › "Imágenes remotas" — ver
    /// <see cref="EditorPreferences.RemoteImages"/> para por qué esto es un interruptor y no un
    /// comportamiento fijo.</summary>
    [ObservableProperty]
    private bool _editorRemoteImages;

    [ObservableProperty]
    private bool _editorSidePanelVisible;

    [ObservableProperty]
    private string _editorFontFamily;

    [ObservableProperty]
    private string _codeFontFamily;

    /// <summary>Vista simplificada de la página de Notas: árbol de carpetas y notas a la izquierda,
    /// pestañas y editor a la derecha, sin barra de formato ni panel lateral de esquema/enlaces/
    /// estadísticas. False deja la vista completa de siempre. Se guarda como el string
    /// "Simple"/"Full" en <see cref="Models.AppSettings.NotesViewMode"/> —mismo criterio que
    /// <see cref="Models.AppSettings.EditorColumnPosition"/>— y se refleja al vuelo en las notas ya
    /// abiertas a través de <see cref="EditorPreferences.SimplifiedNotesView"/>.</summary>
    [ObservableProperty]
    private bool _isSimplifiedNotesView;

    partial void OnEditorFontSizeChanged(double value)
    {
        _settingsService.Settings.EditorFontSize = value;
        DebouncedSave();
        EditorPreferences.FontSize = value;
        OnPropertyChanged(nameof(EditorFontSizeLabel));
    }

    partial void OnEditorColumnWidthChanged(double value)
    {
        _settingsService.Settings.EditorColumnWidth = value;
        DebouncedSave();
        EditorPreferences.ColumnWidth = value;
        OnPropertyChanged(nameof(EditorColumnWidthLabel));
    }

    partial void OnIsColumnLeftAlignedChanged(bool value)
    {
        var position = value ? "Left" : "Center";
        _settingsService.Settings.EditorColumnPosition = position;
        _settingsService.Save();
        EditorPreferences.ColumnPosition = position;
    }

    partial void OnEditorShowScrollbarChanged(bool value)
    {
        _settingsService.Settings.EditorShowScrollbar = value;
        _settingsService.Save();
        EditorPreferences.ShowScrollbar = value;
    }

    partial void OnEditorTabSizeChanged(double value)
    {
        _settingsService.Settings.EditorTabSize = (int)value;
        DebouncedSave();
        EditorPreferences.TabSize = (int)value;
        OnPropertyChanged(nameof(EditorTabSizeLabel));
    }

    partial void OnEditorLineNumbersChanged(bool value)
    {
        _settingsService.Settings.EditorLineNumbers = value;
        _settingsService.Save();
        EditorPreferences.LineNumbers = value;
    }

    partial void OnEditorWordWrapChanged(bool value)
    {
        _settingsService.Settings.EditorWordWrap = value;
        _settingsService.Save();
        EditorPreferences.WordWrap = value;
    }

    partial void OnEditorJustifyTextChanged(bool value)
    {
        _settingsService.Settings.EditorJustifyParagraphs = value;
        _settingsService.Save();
        EditorPreferences.JustifyParagraphs = value;
    }

    partial void OnEditorAutoPairsChanged(bool value)
    {
        _settingsService.Settings.EditorAutoPairs = value;
        _settingsService.Save();
        EditorPreferences.AutoPairs = value;
    }

    /// <summary>Expandir snippets al escribir (FC-04) — ver <see cref="EditorPreferences.SnippetsEnabled"/>.</summary>
    [ObservableProperty]
    private bool _editorSnippetsEnabled;

    partial void OnEditorSnippetsEnabledChanged(bool value)
    {
        _settingsService.Settings.EditorSnippetsEnabled = value;
        _settingsService.Save();
        EditorPreferences.SnippetsEnabled = value;
    }

    partial void OnVaultWatchExternalChangesChanged(bool value)
    {
        _settingsService.Settings.VaultWatchExternalChanges = value;
        _settingsService.Save();
        // VaultChangeWatcher se suscribe a SettingsChanged, que Save acaba de disparar: no hace falta
        // avisarle desde aquí.
        OnPropertyChanged(nameof(CanAutoReloadExternalChanges));
    }

    partial void OnVaultAutoReloadExternalChangesChanged(bool value)
    {
        _settingsService.Settings.VaultAutoReloadExternalChanges = value;
        _settingsService.Save();
    }

    partial void OnEditorRemoteImagesChanged(bool value)
    {
        _settingsService.Settings.EditorRemoteImages = value;
        _settingsService.Save();
        EditorPreferences.RemoteImages = value;
    }

    partial void OnEditorSidePanelVisibleChanged(bool value)
    {
        _settingsService.Settings.EditorSidePanelVisible = value;
        _settingsService.Save();
        EditorPreferences.SidePanelVisible = value;
    }

    partial void OnIsSimplifiedNotesViewChanged(bool value)
    {
        _settingsService.Settings.NotesViewMode = value ? "Simple" : "Full";
        _settingsService.Save();
        EditorPreferences.SimplifiedNotesView = value;
    }

    partial void OnEditorFontFamilyChanged(string value)
    {
        var stored = FromLabel(value);
        _settingsService.Settings.EditorFontFamily = stored;
        _settingsService.Save();
        EditorPreferences.FontFamily = stored;
    }

    partial void OnCodeFontFamilyChanged(string value)
    {
        var stored = FromCodeFontLabel(value);
        _settingsService.Settings.CodeFontFamily = stored;
        _settingsService.Save();
        ApplyCodeFont(stored);
        EditorPreferences.CodeFontFamily = stored;
    }
}
