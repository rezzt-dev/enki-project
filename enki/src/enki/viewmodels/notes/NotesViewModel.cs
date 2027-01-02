using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;
using enki.Services.Export;

namespace enki.ViewModels;

public sealed partial class NotesViewModel : ViewModelBase
{
    private readonly VaultService _vaultService;
    private readonly SessionService _sessionService;
    private readonly KanbanService? _kanbanService;
    private readonly Action<string>? _onOpenLinkedCard;

    /// <summary>Null in tests that don't care about tab persistence — every call site below guards on this
    /// being non-null, same optionality as <see cref="_kanbanService"/>. Restaurar pestañas abiertas
    /// (docs/ajustes-docs/02-productividad-como-app-de-escritorio.md §2).</summary>
    private readonly SettingsService? _settingsService;

    /// <summary>Null in tests that don't care about user-facing failure reporting. Passed through to every
    /// <see cref="EditorViewModel"/> this view model opens (autosave failure) and used directly by the
    /// create/rename/move commands below, so a vault that becomes unavailable mid-session (unplugged drive,
    /// permisos) surfaces a clear notification instead of an unhandled exception
    /// (docs/analisis-proyecto/roadmap.md, Fase 1).</summary>
    private readonly NotificationService? _notificationService;

    /// <summary>Plantillas de notas (<c>NotesViewModel.Templates.cs</c>). Sin estado ni persistencia
    /// propia —lee y escribe directamente sobre <c>&lt;vault&gt;/.enki/templates/</c>—, así que como con
    /// <see cref="_noteSearchService"/> un test que solo quiera un <see cref="NotesViewModel"/> no tiene
    /// que componerlo a mano: se deriva del propio vault cuando no se pasa.</summary>
    private readonly NoteTemplateService _templateService;

    /// <summary>Solo para leer <see cref="Models.VaultSettings.DailyNoteTemplate"/>: qué plantilla aplica
    /// la nota diaria. Null en los tests que no la configuran, y entonces la nota diaria se comporta como
    /// siempre (un encabezado con la fecha).</summary>
    private readonly VaultSettingsService? _vaultSettingsService;

    /// <summary>La nota diaria, entera: qué día es cada nota, cuál es la de hoy, cómo nace de la plantilla
    /// y qué días del calendario de constancia tienen una (<c>NotesViewModel.Daily.cs</c>). Se deriva del
    /// vault y del catálogo de plantillas cuando no se pasa, igual que <see cref="_templateService"/>.</summary>
    private readonly DailyNoteService _dailyNoteService;

    /// <summary>Solo de lectura y solo para la fila de hábitos del calendario de constancia: se leen las
    /// marcas reales de <see cref="HabitService"/>, nunca se escriben desde aquí (los hábitos se marcan en
    /// su propia pantalla). Null en los tests y en cualquier composición sin hábitos, y entonces el panel
    /// se queda solo con las notas diarias.</summary>
    private readonly HabitService? _habitService;

    /// <summary>Saltos a Hábitos y a Estadísticas desde el calendario de constancia — los pone
    /// <see cref="MainWindowViewModel"/>, que es quien sabe navegar entre módulos. Null en los tests, y
    /// entonces esos dos accesos no se muestran.</summary>
    private readonly Action? _onOpenHabits;
    private readonly Action? _onOpenStatistics;

    /// <summary>Vigilante de cambios externos al vault, compartido con cada pestaña que se abre. Opcional
    /// como el resto de servicios de este constructor: un test que solo necesita la lista de notas no
    /// tiene por qué levantar un <see cref="FileSystemWatcher"/> real sobre una carpeta temporal.</summary>
    private readonly VaultChangeWatcher? _changeWatcher;

    // Reloading re-reads and re-parses every note file under the current folder from disk, so a plain
    // per-keystroke call in OnSearchTextChanged would hit the filesystem on every character typed —
    // this collapses a fast burst of keystrokes into a single Reload() once typing pauses.
    private readonly DispatcherTimer _searchDebounceTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };

    public ObservableCollection<NoteCardViewModel> Notes { get; } = [];

    /// <summary>Elementos mostrados en la rejilla principal de Notas: carpetas navegables y, tras ellas,
    /// las notas del folder actual. Se mantiene <see cref="Notes"/> como fuente de datos de las tarjetas
    /// para no romper tests y consumidores existentes; esta colección es la vista proyectada para la UI.</summary>
    public ObservableCollection<object> BrowserItems { get; } = [];

    /// <summary>"{0} notes" chip shown next to the note grid — recomputed whenever <see cref="Notes"/>'
    /// membership changes (see the <c>CollectionChanged</c> subscription in the constructor).</summary>
    public string NotesCountLabel => Plural.Get("Notes_CountLabel", Notes.Count, Notes.Count);
    public ObservableCollection<NoteFolderViewModel> RootFolders { get; } = [];
    public ObservableCollection<SessionOptionViewModel> SessionOptions { get; } = [];

    /// <summary>Every note currently open in a tab, in the order they were opened — the tab strip in
    /// NotesView.axaml binds directly to this. <see cref="ActiveEditor"/> is which of these (if any) is
    /// the one actually shown; both are kept in sync by <see cref="OpenNote"/>/<see cref="CloseEditor"/>
    /// below rather than derived, since "which tab is selected" genuinely is separate state from "which
    /// tabs exist" (closing a background tab shouldn't change the active one, for instance).</summary>
    public ObservableCollection<EditorViewModel> OpenEditors { get; } = [];

    /// <summary>The vault root, or — when a session is selected — that session's own isolated root.
    /// Every folder/note operation below resolves against this instead of the vault path directly, so
    /// browsing, creating and moving notes all stay scoped to whichever workspace is active.</summary>
    public string EffectiveRootPath => SelectedSessionOption?.Session?.RootPath ?? _vaultService.VaultPath;

    /// <summary>True while browsing a password-protected session that isn't currently unlocked — mirrors
    /// <c>FilesViewModel.IsSelectedSessionLocked</c> (docs/version-alfa-3/01-analisis-detallado.md §4.1):
    /// reading a locked session's note content throws <see cref="SessionLockedException"/>, so
    /// <see cref="Reload"/> checks this before ever calling into <see cref="VaultService"/> instead of
    /// letting that exception escape from the notes grid.</summary>
    public bool IsSelectedSessionLocked =>
        SelectedSessionOption?.Session is { IsEncrypted: true } session && !_sessionService.IsUnlocked(session);

    /// <summary>The regular "no notes here" empty state — distinct from <see cref="IsSelectedSessionLocked"/>'s
    /// own placeholder, which takes over instead when the reason the grid is empty is that the session is
    /// locked rather than genuinely having no notes.</summary>
    public bool ShowEmptyState => IsEmpty && !IsSelectedSessionLocked;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private EditorViewModel? _activeEditor;

    /// <summary>Mirrors the active tab's <see cref="EditorViewModel.IsZenMode"/> — the tab strip in
    /// NotesView.axaml binds its own visibility to this (negated), and <c>MainWindowViewModel</c> mirrors
    /// it again to also hide the shell sidebar, so entering zen/focus mode from any open note collapses
    /// the whole chrome around it, not just that tab's own header/toolbar.</summary>
    [ObservableProperty]
    private bool _isZenMode;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private NoteFolderViewModel? _currentFolder;

    [ObservableProperty]
    private bool _isRootDropTarget;

    [ObservableProperty]
    private SessionOptionViewModel? _selectedSessionOption;

    private readonly NoteSearchService _noteSearchService;

    [ObservableProperty]
    private NoteCardViewModel? _notePendingDelete;

    /// <summary>Filtro de etiquetas compartido para el módulo de Notas. Se recarga con las etiquetas
    /// de todas las notas visibles del folder/workspace actual y conserva la selección del usuario al
    /// navegar entre carpetas o sesiones.</summary>
    public TagFilterViewModel TagFilter { get; } = new();

    public string CurrentFolderLabel => CurrentFolder?.Name ?? LocalizationService.Instance["Notes_AllFolderLabel"];

    private string CurrentFolderPath => CurrentFolder?.FullPath ?? EffectiveRootPath;

    public NotesViewModel(VaultService vaultService, SessionService sessionService,
        KanbanService? kanbanService = null, Action<string>? onOpenLinkedCard = null,
        SettingsService? settingsService = null, NotificationService? notificationService = null,
        NoteSearchService? noteSearchService = null, NoteTemplateService? templateService = null,
        VaultSettingsService? vaultSettingsService = null, HabitService? habitService = null,
        Action? onOpenHabits = null, Action? onOpenStatistics = null, VaultChangeWatcher? changeWatcher = null)
    {
        _vaultService = vaultService;
        // Opcional y con valor por defecto derivado del propio vault: el servicio no tiene estado ni
        // persistencia (lee a través de la caché de notas de VaultService), así que un test que solo
        // necesita un NotesViewModel no tiene que componerlo a mano. La app sí pasa el que construye
        // MainWindowViewModel, para que las cuatro superficies de búsqueda compartan instancia.
        _noteSearchService = noteSearchService ?? new NoteSearchService(vaultService);
        _sessionService = sessionService;
        _kanbanService = kanbanService;
        _onOpenLinkedCard = onOpenLinkedCard;
        _settingsService = settingsService;
        if (_settingsService is not null)
            _settingsService.WorkspaceSessionChanged += SelectSession;
        _notificationService = notificationService;
        InitializeFolderManager();
        _templateService = templateService ?? new NoteTemplateService(vaultService);
        _vaultSettingsService = vaultSettingsService;
        _dailyNoteService = new DailyNoteService(vaultService, _templateService, vaultSettingsService);
        _habitService = habitService;
        _onOpenHabits = onOpenHabits;
        _onOpenStatistics = onOpenStatistics;
        _changeWatcher = changeWatcher;
        // Un cambio externo aceptado en una pestaña (recarga silenciosa o conflicto resuelto) puede haber
        // cambiado título, etiquetas o vista previa de la nota: la rejilla y el árbol se enteran por el
        // evento del servicio, sin que el editor tenga que conocer esta pantalla — mismo desacople que
        // KanbanService.BoardChanged.
        vaultService.ExternalChangeApplied += _ => Reload();
        _searchDebounceTimer.Tick += (_, _) =>
        {
            _searchDebounceTimer.Stop();
            Reload();
        };
        Notes.CollectionChanged += (_, _) => OnPropertyChanged(nameof(NotesCountLabel));
        TagFilter.Changed += Reload;

        // Antes de ReloadSessions: seleccionar la sesión inicial dispara ya un Reload(), que a su vez
        // construye el árbol del panel lateral — así la vista simplificada arranca poblada sin necesitar
        // una recarga extra (ver NotesViewModel.SimpleView.cs).
        InitializeSimpleView();
        ReloadSessions();
    }

    /// <summary>Refresca las etiquetas localizadas cuando <see cref="MainWindowViewModel"/> coordina
    /// un cambio de idioma en tiempo real (i18n Fase 4).</summary>
    public void RefreshLocalizedLabels()
    {
        FolderManager.RefreshLocalizedLabels();
        OnPropertyChanged(nameof(NotesCountLabel));
        OnPropertyChanged(nameof(CurrentFolderLabel));
        // Solo se anunciaba desde OnIsSimplifiedViewChanged, y el modo de vista no cambia al cambiar de
        // idioma: sin esto el tooltip del botón "nueva nota" se quedaba en el idioma anterior.
        OnPropertyChanged(nameof(NewTabTooltip));
        Reload();
        // El calendario de constancia lleva nombres de día y textos formateados: si está abierto al
        // cambiar de idioma, se reconstruye en vez de quedarse en el idioma anterior.
        if (IsConsistencyOpen) ReloadConsistency();
        foreach (var editor in OpenEditors) editor.RefreshLocalizedLabels();
    }

    partial void OnSearchTextChanged(string value)
    {
        _searchDebounceTimer.Stop();
        _searchDebounceTimer.Start();
    }

    partial void OnCurrentFolderChanged(NoteFolderViewModel? value)
    {
        OnPropertyChanged(nameof(CurrentFolderLabel));
        Reload();
    }

    partial void OnSelectedSessionOptionChanged(SessionOptionViewModel? value)
    {
        OnPropertyChanged(nameof(CanPinSelectedSession));
        OnPropertyChanged(nameof(IsSelectedSessionPinned));
        FolderManager.CloseCommand.Execute(null);
        OnPropertyChanged(nameof(EffectiveRootPath));
        // Al elegir otra sesión en el selector, el editor anterior ya no representa el espacio visible.
        if (!_syncingEditorSession && ActiveEditor is { } editor &&
            !VaultService.IsWithinFolder(editor.Note.FullPath, EffectiveRootPath))
            ActiveEditor = null;
        OnPropertyChanged(nameof(IsSelectedSessionLocked));
        OnPropertyChanged(nameof(ShowEmptyState));
        CurrentFolder = null;
        PersistSelectedSession();
        ReloadFolders();
        Reload();
    }

    /// <summary>Publica la sesión común a Notas y Archivos y la guarda entre arranques.</summary>
    private void PersistSelectedSession()
    {
        _settingsService?.SelectWorkspaceSession(SelectedSessionOption?.Session?.Id);
    }

    partial void OnIsEmptyChanged(bool value) => OnPropertyChanged(nameof(ShowEmptyState));

    // Mirrors "which tab is selected" onto each EditorViewModel itself (see IsActive's doc comment there)
    // purely so the tab strip can highlight it — nothing about editing/saving depends on this.
    partial void OnActiveEditorChanged(EditorViewModel? oldValue, EditorViewModel? newValue)
    {
        if (newValue is not null)
        {
            SelectSessionForEditor(newValue);
            var parent = Path.GetDirectoryName(newValue.Note.FullPath);
            CurrentFolder = parent is null || VaultService.PathsEqual(parent, EffectiveRootPath)
                ? null : FindFolder(RootFolders, parent);
        }
        if (oldValue is not null)
        {
            oldValue.IsActive = false;
            oldValue.PropertyChanged -= OnActiveEditorPropertyChanged;
        }
        if (newValue is not null)
        {
            newValue.IsActive = true;
            newValue.PropertyChanged += OnActiveEditorPropertyChanged;
        }
        IsZenMode = newValue?.IsZenMode ?? false;
        SyncSimpleTreeSelection();
        PersistOpenTabs();
    }

    private bool _syncingEditorSession;

    private void SelectSessionForEditor(EditorViewModel editor)
    {
        var session = SessionOptions.FirstOrDefault(option => option.Session is { } candidate &&
            VaultService.IsWithinFolder(editor.Note.FullPath, candidate.RootPath));
        var option = session ?? SessionOptions.FirstOrDefault(candidate => candidate.IsVault);
        if (option is null || ReferenceEquals(option, SelectedSessionOption)) return;
        _syncingEditorSession = true;
        try { SelectedSessionOption = option; }
        finally { _syncingEditorSession = false; }
    }

    /// <summary>Keeps <see cref="IsZenMode"/> in lockstep with whichever tab is currently active — zen
    /// mode is a shared, transient flag (<see cref="EditorPreferences.IsZenMode"/>) every open tab mirrors,
    /// so this only needs to react to the *active* one's own copy changing, not re-derive anything from
    /// the others.</summary>
    private void OnActiveEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.IsZenMode) && sender is EditorViewModel editor)
            IsZenMode = editor.IsZenMode;
    }

    /// <summary>Escribe qué pestañas están abiertas y cuál es la activa en <see cref="AppSettings.OpenNotePaths"/>/
    /// <see cref="AppSettings.ActiveNotePath"/> — llamado tras cada cambio estructural de
    /// <see cref="OpenEditors"/> (abrir, cerrar, cerrar todas, reordenar) y tras cada cambio de
    /// <see cref="ActiveEditor"/>. No-op en tests que construyen este viewmodel sin
    /// <see cref="SettingsService"/>.</summary>
    private void PersistOpenTabs()
    {
        if (_settingsService is null) return;
        _settingsService.Settings.OpenNotePaths = OpenEditors.Select(e => e.Note.FullPath).ToList();
        _settingsService.Settings.ActiveNotePath = ActiveEditor?.Note.FullPath;
        _settingsService.Save();
    }

    /// <summary>Reabre, en orden, las pestañas guardadas de la sesión anterior (docs/ajustes-docs/
    /// 02-productividad-como-app-de-escritorio.md §2) — llamado una vez desde
    /// <c>MainWindowViewModel.InitializeShell</c> justo después de construir este viewmodel. Una ruta que
    /// ya no exista (nota borrada/movida fuera de lo que se sigue) se ignora en silencio, mismo criterio
    /// tolerante que el resto de la restauración de estado en la app.</summary>
    public void RestoreOpenTabs()
    {
        if (_settingsService is null) return;
        var paths = _settingsService.Settings.OpenNotePaths;
        if (paths.Count == 0) return;

        var activePath = _settingsService.Settings.ActiveNotePath;
        foreach (var path in paths)
        {
            // Every encrypted session starts locked on process launch, so a tab left open on one of its
            // notes at the previous shutdown can't be restored now — skip it the same tolerant way a
            // deleted/moved path already is, instead of letting GetNote throw SessionLockedException
            // straight out of shell initialization (docs/version-alfa-3/01-analisis-detallado.md §4.1).
            if (_vaultService.IsPathInLockedSession(path)) continue;

            var note = _vaultService.GetNote(path);
            if (note is not null) OpenNote(note);
        }

        if (activePath is not null)
        {
            var match = OpenEditors.FirstOrDefault(e =>
                VaultService.PathsEqual(e.Note.FullPath, activePath));
            if (match is not null) ActiveEditor = match;
        }
    }

    /// <summary>Refreshes the session picker (vault + every session, alphabetically), keeping the current
    /// selection if it still exists. Called on startup and whenever a session is created/renamed/deleted,
    /// whether that happened here or on the Sessions page.</summary>
    public void ReloadSessions(bool restoreStoredSelection = false)
    {
        // En el arranque todavía no hay selección viva, y ahí es donde entra la guardada: la sesión con la
        // que se cerró la app. Las recargas normales conservan la selección viva; al cambiar de vault
        // se restaura expresamente la elección guardada para el nuevo vault.
        var targetId = restoreStoredSelection
            ? _settingsService?.Settings.WorkspaceSessionId
            : SelectedSessionOption?.Session?.Id ?? _settingsService?.Settings.WorkspaceSessionId;

        SessionOptions.Clear();
        SessionOptions.Add(new SessionOptionViewModel(null));
        foreach (var session in _sessionService.List()) SessionOptions.Add(new SessionOptionViewModel(session));

        // Una sesión cifrada arranca siempre bloqueada y aun así se vuelve a elegir: la sección ya sabe
        // enseñar ese estado ("desbloquéala en Sesiones"), y devolver al usuario al vault sería perder
        // justo la elección que se quería recordar.
        SelectedSessionOption = targetId is null
            ? SessionOptions[0]
            : SessionOptions.FirstOrDefault(o => o.Session?.Id == targetId) ?? SessionOptions[0];
    }

    /// <summary>Switches the active workspace to the given session (or the vault, if null) — used when
    /// jumping here from the Sessions page.</summary>
    public void SelectSession(string? sessionId)
    {
        var match = sessionId is null
            ? SessionOptions.FirstOrDefault(o => o.IsVault)
            : SessionOptions.FirstOrDefault(o => o.Session?.Id == sessionId);
        if (match is not null) SelectedSessionOption = match;
    }

    public void Reload()
    {
        using var span = InteractionTrace.Measure("Notas.Recargar");
        EnsureQueryVault();
        if (IsSelectedSessionLocked) FolderManager.CloseCommand.Execute(null);
        PasteEntryCommand.NotifyCanExecuteChanged();
        CopyEntryCommand.NotifyCanExecuteChanged();
        CutEntryCommand.NotifyCanExecuteChanged();
        CancelListing();
        if (IsSelectedSessionLocked)
        {
            Notes.Clear();
            BrowserItems.Clear();
            _listedNotes.Clear();
            _tagsToSelect = null;
            IsEmpty = true;
            TagFilter.Reload([]);
            ReloadSimpleTree();
            NotifyFilterState();
            return;
        }

        // El árbol de la vista simplificada mira el mismo disco que esta rejilla, así que cualquier cosa
        // que invalide una invalida el otro — un único punto de recarga en vez de que cada comando tenga
        // que acordarse de refrescar los dos. No-op mientras la vista simplificada está desactivada.
        ReloadSimpleTree();

        // Con búsqueda activa el filtrado se delega en NoteSearchService, que mira el cuerpo completo de
        // cada nota; antes se comparaba contra NoteFile.Preview y una nota solo aparecía si la palabra
        // buscada caía dentro de sus primeros 160 caracteres. Eso y las subcarpetas leen muchas notas, así
        // que van en segundo plano (ver NotesViewModel.Listing.cs).
        if (NeedsBackgroundListing)
        {
            RefreshListingInBackground();
            UpdateCutAppearance();
            ApplyPinnedState();
            NotifyFilterState();
            return;
        }

        var query = CurrentQuery();
        var all = _vaultService.GetNotes(CurrentFolderPath);
        ApplyListing(query, all, NoteQueryService.Filter(all, query));
    }

    private void ApplyListing(NoteQuery query, IReadOnlyList<NoteFile> all, IEnumerable<NoteFile> filtered)
    {
        _listingEpoch = _vaultService.ContentPurgeEpoch;
        RememberListedNotes(all);
        // `all` es la carpeta entera sin filtrar: la lista de etiquetas no debe encogerse según lo que haya
        // escrito el usuario en el buscador.
        var tags = all.SelectMany(n => n.Tags).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (_tagsToSelect is { } wanted)
        {
            _tagsToSelect = null;
            TagFilter.Reload(tags);
            TagFilter.SelectTags(wanted);
        }

        var selectedTags = TagFilter.SelectedTags.ToList();
        if (selectedTags.Count > 0)
        {
            filtered = filtered.Where(n => n.Tags.Any(tag =>
                selectedTags.Contains(tag, StringComparer.OrdinalIgnoreCase)));
        }

        Notes.Clear();
        foreach (var note in filtered) Notes.Add(new NoteCardViewModel(note));

        BrowserItems.Clear();
        var hasSearch = !string.IsNullOrWhiteSpace(query.Text) ||
            query.Tag.Length > 0 || query.PropertyKey.Length > 0 ||
            query.ModifiedFrom.Length > 0 || query.ModifiedTo.Length > 0 ||
            query.DatePropertyKey.Length > 0 ||
            query.IncludeSubfolders;
        if (!hasSearch)
        {
            if (CurrentFolder is not null)
            {
                var parentPath = Path.GetDirectoryName(CurrentFolder.FullPath);
                if (!string.IsNullOrEmpty(parentPath))
                    BrowserItems.Add(new NoteFolderCardViewModel("..", parentPath, isParent: true));
            }

            foreach (var folder in _vaultService.GetFolderTree(CurrentFolderPath))
                BrowserItems.Add(new NoteFolderCardViewModel(folder.Name, folder.FullPath));
        }

        foreach (var note in Notes) BrowserItems.Add(note);

        IsEmpty = BrowserItems.Count == 0;

        TagFilter.Reload(tags);
        UpdateCutAppearance();
        ApplyPinnedState();
        NotifyFilterState();
    }

    public void ReloadFolders()
    {
        // On the very first call RootFolders is empty, so there is no in-memory expand state to
        // preserve — fall back to whatever the user had last time (persisted in settings). On
        // every subsequent call the in-memory state (kept up-to-date by the OnExpandedChanged
        // callback) is authoritative.
        var expandedPaths = RootFolders.Count > 0
            ? CollectExpandedPaths(RootFolders).ToHashSet()
            : new HashSet<string>(_settingsService?.Settings.NotesExpandedFolderPaths ?? []);
        var selectedPath = CurrentFolder?.FullPath;

        RootFolders.Clear();
        foreach (var folder in _vaultService.GetFolderTree(EffectiveRootPath))
        {
            var vm = new NoteFolderViewModel(folder) { OnExpandedChanged = PersistExpandedFolders };
            ApplyExpandedState(vm, expandedPaths);
            RootFolders.Add(vm);
        }

        CurrentFolder = selectedPath is null ? null : FindFolder(RootFolders, selectedPath);
        UpdateCutAppearance();
    }

    private static IEnumerable<string> CollectExpandedPaths(IEnumerable<NoteFolderViewModel> folders)
    {
        foreach (var folder in folders)
        {
            if (folder.IsExpanded) yield return folder.FullPath;
            foreach (var path in CollectExpandedPaths(folder.Children)) yield return path;
        }
    }

    private static void ApplyExpandedState(NoteFolderViewModel folder, HashSet<string> expandedPaths)
    {
        folder.IsExpanded = expandedPaths.Count > 0 && expandedPaths.Contains(folder.FullPath);
        foreach (var child in folder.Children) ApplyExpandedState(child, expandedPaths);
    }

    /// <summary>Writes the currently expanded folder paths to <see cref="AppSettings"/> so they
    /// survive an app restart — called from <see cref="NoteFolderViewModel.OnExpandedChanged"/>
    /// whenever the user toggles any folder in the sidebar.</summary>
    private void PersistExpandedFolders()
    {
        if (_settingsService is null) return;
        _settingsService.Settings.NotesExpandedFolderPaths = CollectExpandedPaths(RootFolders).ToList();
        _settingsService.Save();
    }

    private static NoteFolderViewModel? FindFolder(IEnumerable<NoteFolderViewModel> folders, string path)
    {
        foreach (var folder in folders)
        {
            if (folder.FullPath == path) return folder;
            var found = FindFolder(folder.Children, path);
            if (found is not null) return found;
        }
        return null;
    }

    [RelayCommand]
    private void NewNote()
    {
        NoteFile note;
        try
        {
            note = _vaultService.CreateNote(LocalizationService.Instance["Vault_DefaultNoteTitle"], CurrentFolderPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            NotifyVaultWriteFailed(ex);
            return;
        }

        Reload();
        OpenNote(note);
    }

    /// <summary>Shared failure reporting for the create/rename/move commands below — a vault write that
    /// fails (unplugged drive, permisos) logs the exception and surfaces a translated notification instead
    /// of leaving the command silently do nothing (docs/analisis-proyecto/roadmap.md, Fase 1).</summary>
    private void NotifyVaultWriteFailed(Exception ex)
    {
        LogService.Error("Fallo al escribir en el vault desde Documentos", ex);
        _notificationService?.PushLocalized(
            LocalizedTextFormatter.Format("Notification_VaultWriteFailed_Title"),
            VaultFailureReasons.DescribeLocalized(ex),
            NotificationSeverity.Error);
    }

    [RelayCommand]
    private async Task Import()
    {
        var topLevel = App.MainWindowRef is not null
            ? Avalonia.Controls.TopLevel.GetTopLevel(App.MainWindowRef)
            : null;
        if (topLevel?.StorageProvider is null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = LocalizationService.Instance["Notes_ImportFileDialog_Title"],
            AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType("Markdown") { Patterns = ["*.md", "*.markdown"] }]
        });

        var paths = files.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
        var destination = CurrentFolderPath;
        using (_vaultService.BeginBatch())
        {
            await Task.Run(() =>
            {
                foreach (var path in paths) _vaultService.ImportFile(path, destination);
            });
        }

        if (files.Count > 0) Reload();
    }

    // ===================== Exportar (propuesta 6, docs/propuesta-nuevas-funcionalidades.md) =====================

    /// <summary>"Exportar como HTML…" desde el menú contextual de una tarjeta de nota.</summary>
    [RelayCommand]
    private async Task ExportNoteAsHtml(NoteCardViewModel card)
    {
        if (!TryReadContentForExport(card.Note, out var content)) return;
        await ExportNoteAsHtmlAsync(card.Note, content);
    }

    /// <summary>Exportación HTML directa (diálogo de guardar + escribir archivo + aviso), compartida por
    /// la tarjeta y por el editor (que la invoca con el texto en vivo de su documento).</summary>
    private async Task ExportNoteAsHtmlAsync(NoteFile note, string content)
    {
        var topLevel = App.MainWindowRef is not null
            ? Avalonia.Controls.TopLevel.GetTopLevel(App.MainWindowRef)
            : null;
        await NoteExportService.ExportHtmlAsync(note, content, includeTags: true, _vaultService.VaultPath,
            topLevel, NotifyCallback);
    }

    // ===================== Exportar a PDF y a imagen =====================
    // Mismo flujo que la exportación a HTML de aquí arriba (contenido en vivo si la nota está abierta,
    // diálogo del sistema, aviso por NotifyCallback); lo que cambia es que el documento lo compone y lo
    // dibuja Services.Export.NoteDocumentExporter en vez de NoteExportRenderer.

    /// <summary>Si hay una exportación de nota a PDF o PNG en curso. Mientras dura no se puede lanzar otra
    /// (componer una nota con muchas imágenes lleva unos segundos, y un segundo clic impaciente no debe
    /// abrir otro diálogo de guardado encima) y el botón de exportar del editor enseña que está
    /// trabajando.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportNoteAsPdfCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportNoteAsPngCommand))]
    private bool _isExportingNote;

    private bool CanExportNote() => !IsExportingNote;

    /// <summary>"Exportar como PNG…" desde el menú contextual de una tarjeta de nota.</summary>
    [RelayCommand(CanExecute = nameof(CanExportNote))]
    private Task ExportNoteAsPng(NoteCardViewModel card) => ExportNoteDocumentAsync(card.Note, ExportFormat.Png);

    /// <summary>"Exportar como PDF…" desde el menú contextual de una tarjeta de nota.</summary>
    [RelayCommand(CanExecute = nameof(CanExportNote))]
    private Task ExportNoteAsPdf(NoteCardViewModel card) => ExportNoteDocumentAsync(card.Note, ExportFormat.Pdf);

    /// <summary>Exporta la nota activa; no hace nada si no hay ninguna abierta. Es la entrada desde la
    /// paleta de comandos, donde no hay tarjeta sobre la que hacer clic derecho.</summary>
    public Task ExportActiveNoteAsync(ExportFormat format) =>
        ActiveEditor?.Note is { } note ? ExportNoteDocumentAsync(note, format) : Task.CompletedTask;

    /// <summary>Exportación a PDF o PNG compartida por la tarjeta, la paleta de comandos y el botón de
    /// exportar del editor (que la recibe como callback). Una segunda petición mientras otra sigue en
    /// curso se ignora.</summary>
    private async Task ExportNoteDocumentAsync(NoteFile note, ExportFormat format)
    {
        if (IsExportingNote || !TryReadContentForExport(note, out var content)) return;

        var topLevel = App.MainWindowRef is not null
            ? Avalonia.Controls.TopLevel.GetTopLevel(App.MainWindowRef)
            : null;

        IsExportingNote = true;
        try
        {
            await ViewExportService.ExportNoteAsync(BuildExportSource(note, content), format, topLevel, NotifyCallback);
        }
        finally
        {
            IsExportingNote = false;
        }
    }

    /// <summary>Lo que el exportador necesita de la nota, con las lecturas del vault que ya usa el editor:
    /// <see cref="VaultService.ReadFileBytes"/> para sus imágenes —la que descifra sola una sesión
    /// protegida— y <see cref="NoteTransclusionService"/> para sus <c>![[…]]</c>, sobre las notas reales.
    /// Las etiquetas salen del texto que se exporta y no de la última lectura de disco, para que un cambio
    /// aún sin guardar salga también en la cabecera.</summary>
    private NoteExportSource BuildExportSource(NoteFile note, string content)
    {
        var transclusions = new NoteTransclusionService(_vaultService);
        // La lista de notas del vault solo se lee si la nota transcluye alguna: es la misma lista de
        // alcance que usan los wikilinks, y leerla entera para una nota sin transclusiones sería gasto.
        IReadOnlyList<NoteFile>? scope = null;
        return new NoteExportSource(note.Title, content, NoteTagHelper.ExtractTags(content), note.FullPath,
            _vaultService.VaultPath, _vaultService.ReadFileBytes,
            (reference, ancestry) => transclusions.Resolve(reference, scope ??= _vaultService.GetAllNotesAcrossVault(), ancestry));
    }

    /// <summary><see cref="NotificationService.Push"/> como callback suelto (o null en tests sin servicio)
    /// — lo recibe <see cref="NoteExportService"/> para anunciar éxito/fallo sin referenciar el servicio
    /// directamente. La lambda es necesaria: <c>Push</c> devuelve el <see cref="AppNotification"/> creado,
    /// así que no convierte directamente a un <c>Action</c>.</summary>
    private Action<LocalizedText, LocalizedText, NotificationSeverity>? NotifyCallback =>
        _notificationService is null
            ? null
            : (title, message, severity) => _notificationService.PushLocalized(
                title,
                message,
                severity);

    /// <summary>Contenido a exportar: si la nota está abierta en una pestaña, el texto en vivo de su
    /// documento (incluye cambios aún sin guardar — lo que el usuario ve es lo que se exporta); si no, el
    /// contenido de disco. Un fallo de lectura se notifica y aborta la exportación en vez de exportar una
    /// nota vacía (docs/analisis-proyecto/roadmap.md, Fase 1).</summary>
    private bool TryReadContentForExport(NoteFile note, out string content)
    {
        var openEditor = OpenEditors.FirstOrDefault(e => VaultService.PathsEqual(e.Note.FullPath, note.FullPath));
        if (openEditor is not null)
        {
            content = openEditor.Document.Text;
            return true;
        }

        try
        {
            content = _vaultService.ReadFromDisk(note.FullPath)?.Content
                ?? throw new FileNotFoundException("La nota ya no existe.", note.FullPath);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            LogService.Error($"No se pudo leer la nota '{note.FullPath}' para exportarla", ex);
            _notificationService?.PushLocalized(
                LocalizedTextFormatter.Format("Notification_NoteExportFailed_Title"),
                VaultFailureReasons.DescribeLocalized(ex),
                NotificationSeverity.Error);
            content = string.Empty;
            return false;
        }
    }

    /// <summary>Opens a note in its own tab, or — if it's already open — just switches to that existing
    /// tab instead of opening a second one for the same file. Matched by full path since that's what
    /// actually identifies "the same note on disk" (NoteFile instances handed in from different callers —
    /// a note card, a graph node, the dashboard — aren't reference-equal even for the same file).</summary>
    /// <summary>Abre la nota en una pestaña del editor (o activa la que ya la tuviera abierta). Con
    /// <paramref name="caretOffset"/> el cursor aterriza en esa posición del documento en vez de al
    /// principio — lo que usa la búsqueda global para llevar al usuario a la línea donde apareció el texto
    /// que buscaba, no solo a la nota que lo contiene.</summary>
    public void OpenNote(NoteFile note, int? caretOffset = null)
    {
        var existing = OpenEditors.FirstOrDefault(e =>
            VaultService.PathsEqual(e.Note.FullPath, note.FullPath));
        if (existing is not null)
        {
            ActiveEditor = existing;
            CloseSimpleNavigator();
            if (caretOffset is { } offset) existing.RequestCaretAt(offset);
            return;
        }

        using var span = InteractionTrace.Measure("Notas.AbrirPestaña");

        // The closure below captures the `editor` variable itself, not its value at this point (still
        // null) — by the time Back/Delete actually invoke it, the assignment on the next line has already
        // run, so it correctly closes this specific tab rather than whichever one was active at the time.
        EditorViewModel? editor = null;
        try
        {
            editor = new EditorViewModel(_vaultService, note, () => CloseEditor(editor!), Reload,
                target => OpenNote(target), _kanbanService, _onOpenLinkedCard, _settingsService, _notificationService,
                onExportHtml: (n, content) => _ = ExportNoteAsHtmlAsync(n, content), sessionService: _sessionService,
                dailyNoteService: _dailyNoteService, onOpenDailyNoteFor: OpenDailyNoteFor,
                changeWatcher: _changeWatcher, onExportDocument: ExportNoteDocumentAsync, linksOnDemand: true,
                onSaved: OnNoteSaved);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            LogService.Error($"No se pudo abrir la nota '{note.FullPath}'", ex);
            _notificationService?.PushLocalized(
                LocalizedTextFormatter.Format("Notification_NoteOpenFailed_Title"),
                VaultFailureReasons.DescribeLocalized(ex), NotificationSeverity.Error);
            return;
        }
        // Antes de añadir la pestaña: EditorView lee LastCaretOffset al enlazarse con el viewmodel, y ese
        // enlace ocurre como consecuencia de las dos líneas siguientes.
        if (caretOffset is { } newTabOffset) editor.RequestCaretAt(newTabOffset);
        OpenEditors.Add(editor);
        ActiveEditor = editor;
        CloseSimpleNavigator();
    }

    [RelayCommand]
    private void OpenCard(NoteCardViewModel card) => OpenNote(card.Note);

    [RelayCommand]
    private void SelectEditor(EditorViewModel editor) => ActiveEditor = editor;

    /// <summary>Backs the "+" button on the tab strip — switches to browsing mode (the note/folder grid)
    /// without touching <see cref="OpenEditors"/>, so existing tabs stay open and the user can pick one of
    /// them, an existing note from the grid, or <see cref="NewNoteCommand"/> to actually create a new one.</summary>
    [RelayCommand]
    private void ShowBrowsingMode() => ActiveEditor = null;

    /// <summary>Backs the <c>Ctrl+Shift+Enter</c> shortcut in NotesView.axaml — forwarded to the active
    /// tab's own command instead of duplicating its toggle logic, so it works regardless of exactly which
    /// control inside the note has keyboard focus.</summary>
    [RelayCommand]
    private void ToggleZenMode() => ActiveEditor?.ToggleZenModeCommand.Execute(null);

    [RelayCommand]
    private void CloseEditorTab(EditorViewModel editor) => CloseEditor(editor);

    [RelayCommand]
    private void CloseActiveEditor()
    {
        if (ActiveEditor is not null) CloseEditor(ActiveEditor);
    }

    [RelayCommand]
    private void CloseAllEditors()
    {
        if (OpenEditors.Count == 0) return;
        foreach (var editor in OpenEditors.ToList())
            if (editor.Close()) OpenEditors.Remove(editor);
        if (ActiveEditor is not null && !OpenEditors.Contains(ActiveEditor))
            ActiveEditor = OpenEditors.FirstOrDefault();
        PersistOpenTabs();
        Reload();
    }

    /// <summary>Writes out every open tab's debounced pending change immediately — called right before the
    /// app window closes (see MainWindow.axaml.cs), since a tab nobody keeps open long enough for
    /// <see cref="EditorViewModel"/>'s save timer to fire would otherwise lose whatever was typed in the
    /// last few hundred milliseconds before the window shut.</summary>
    public void FlushAllEditors()
    {
        foreach (var editor in OpenEditors) editor.FlushPendingSave();
    }

    /// <summary>Called from <see cref="SessionsViewModel.LockSession"/>, while <paramref name="session"/>'s
    /// DEK is still unlocked, right before it actually drops it — closes every open tab on one of that
    /// session's notes instead of leaving its decrypted content sitting on screen and its autosave quietly
    /// failing on every tick once the DEK is gone (docs/version-alfa-3/01-analisis-detallado.md §4.1: the
    /// padlock in Sesiones looked closed while an already-open tab kept showing and letting the user edit
    /// plain-text content underneath it). Flushing first, while still unlocked, means nothing typed in an
    /// affected tab is lost by being closed out from under the user.</summary>
    public bool CloseEditorsForLockedSession(Session session)
    {
        if (!CloseEditorsUnderSession(session, out var closed)) return false;
        if (closed == 0) return true;

        _notificationService?.PushLocalized(
            LocalizedTextFormatter.Format("Notification_SessionLockedTabsClosed_Title"),
            LocalizedTextFormatter.Format("Notification_SessionLockedTabsClosed_Message", session.Name),
            NotificationSeverity.Info);
        return true;
    }

    /// <summary>Cierra, guardando antes, todas las pestañas de notas de <paramref name="session"/>. Devuelve
    /// <see langword="false"/> —sin cerrar ninguna— si algún borrador no se pudo conservar. Lo comparten el
    /// bloqueo de una sesión y su envío a la papelera por el asistente.</summary>
    public bool CloseEditorsUnderSession(Session session, out int closed)
    {
        closed = 0;
        var affected = OpenEditors.Where(e => IsUnderSessionRoot(e.Note.FullPath, session.RootPath)).ToList();
        if (affected.Count == 0) return true;

        // No se elimina la clave si algún borrador no pudo persistirse. Los editores siguen vivos.
        foreach (var editor in affected)
            if (!editor.TryPrepareClose()) return false;

        foreach (var editor in affected)
        {
            if (!editor.Close()) return false;
            OpenEditors.Remove(editor);
            closed++;
        }

        if (ActiveEditor is not null && affected.Contains(ActiveEditor))
            ActiveEditor = OpenEditors.FirstOrDefault();

        PersistOpenTabs();
        Reload();
        return true;
    }

    // ===================== Cambios del asistente =====================

    /// <summary>Antes de que el asistente modifique, mueva o borre una nota: si está abierta, vuelca lo que su
    /// pestaña tenga sin guardar y devuelve <see langword="false"/> si queda un conflicto sin resolver — el
    /// mismo criterio que mover una nota desde la rejilla (<see cref="MoveNoteToFolder"/>).</summary>
    public bool PrepareAssistantNoteChange(string path) =>
        OpenEditors.FirstOrDefault(e => VaultService.PathsEqual(e.Note.FullPath, path)) is not { } editor
        || editor.PrepareFileTransfer();

    /// <summary>Después: la pestaña de la nota sigue a su archivo si se renombró o movió, recarga el contenido
    /// nuevo si solo cambió (recarga silenciosa de un cambio externo: la pestaña ya no tenía nada sin guardar)
    /// y se cierra si la nota se envió a la papelera — lo mismo que cuando lo hace el usuario desde la app.</summary>
    public void ApplyAssistantNoteChange(string oldPath, NoteFile? updated)
    {
        if (OpenEditors.FirstOrDefault(e => VaultService.PathsEqual(e.Note.FullPath, oldPath)) is not { } editor) return;
        if (updated is null)
        {
            CloseEditor(editor);
        }
        else if (!VaultService.PathsEqual(oldPath, updated.FullPath))
        {
            editor.SyncTransferredNote(updated);
            PersistOpenTabs();
        }
        else
        {
            editor.HandleExternalChange(new VaultExternalChange(oldPath, VaultExternalChangeKind.Modified));
        }
    }

    private static bool IsUnderSessionRoot(string fullPath, string sessionRootPath)
    {
        var relative = Path.GetRelativePath(sessionRootPath, fullPath);
        return !relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative);
    }

    [RelayCommand]
    private void SelectNextEditor() => CycleActiveEditor(1);

    [RelayCommand]
    private void SelectPreviousEditor() => CycleActiveEditor(-1);

    private void CycleActiveEditor(int direction)
    {
        if (OpenEditors.Count < 2 || ActiveEditor is null) return;
        var index = OpenEditors.IndexOf(ActiveEditor);
        ActiveEditor = OpenEditors[(index + direction + OpenEditors.Count) % OpenEditors.Count];
    }

    [RelayCommand]
    private void MoveEditorLeft() => MoveActiveEditor(-1);

    [RelayCommand]
    private void MoveEditorRight() => MoveActiveEditor(1);

    // Como en un navegador: se detiene en los extremos, sin dar la vuelta.
    private void MoveActiveEditor(int direction)
    {
        if (ActiveEditor is null) return;
        var index = OpenEditors.IndexOf(ActiveEditor) + direction;
        if (index >= 0 && index < OpenEditors.Count) ReorderEditor(ActiveEditor, OpenEditors[index]);
    }

    /// <summary>Reorders the tab strip by moving <paramref name="source"/> to sit where
    /// <paramref name="target"/> currently is — driven by dragging a tab in NotesView.axaml.cs. Doesn't
    /// touch <see cref="ActiveEditor"/>: reordering tabs shouldn't change which one is selected.</summary>
    public void ReorderEditor(EditorViewModel source, EditorViewModel target)
    {
        if (source == target) return;
        var oldIndex = OpenEditors.IndexOf(source);
        var newIndex = OpenEditors.IndexOf(target);
        if (oldIndex < 0 || newIndex < 0) return;
        OpenEditors.Move(oldIndex, newIndex);
        PersistOpenTabs();
    }

    private void CloseEditor(EditorViewModel editor)
    {
        var index = OpenEditors.IndexOf(editor);
        if (index < 0) return;

        if (!editor.Close()) return;
        OpenEditors.RemoveAt(index);
        if (ActiveEditor == editor)
        {
            // Falls back to whichever tab now sits at the same index (the next one over), same convention
            // browsers/editors use when closing the active tab — or back to browsing mode if that was the
            // last tab open.
            ActiveEditor = OpenEditors.Count == 0 ? null : OpenEditors[Math.Min(index, OpenEditors.Count - 1)];
        }
        else
        {
            // Closing a background tab doesn't change ActiveEditor, so OnActiveEditorChanged (which also
            // persists) never fires — persist explicitly here so the closed tab still drops out of
            // AppSettings.OpenNotePaths.
            PersistOpenTabs();
        }

        Reload();
    }

    [RelayCommand]
    private void SelectFolder(NoteFolderViewModel? folder) => CurrentFolder = folder;

    [RelayCommand]
    private void OpenFolderCard(NoteFolderCardViewModel card)
    {
        if (card.IsParent)
        {
            CurrentFolder = string.IsNullOrEmpty(card.FullPath)
                ? null
                : FindFolder(RootFolders, card.FullPath);
            return;
        }

        CurrentFolder = FindFolder(RootFolders, card.FullPath);
    }

    [RelayCommand]
    private void CreateSubfolder(NoteFolderViewModel folder)
    {
        NoteFolder created;
        try { created = _vaultService.CreateManagedFolder(folder.FullPath, LocalizationService.Instance["Vault_DefaultFolderName"]); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            NotifyVaultWriteFailed(ex);
            return;
        }
        ReloadFolders();

        var vm = FindFolder(RootFolders, created.FullPath);
        if (vm is null) return;
        vm.EditingName = vm.Name;
        vm.IsRenaming = true;
    }

    [RelayCommand]
    private void NewFolder()
    {
        NoteFolder created;
        try { created = _vaultService.CreateManagedFolder(CurrentFolderPath, LocalizationService.Instance["Vault_DefaultFolderName"]); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            NotifyVaultWriteFailed(ex);
            return;
        }
        ReloadFolders();

        var vm = FindFolder(RootFolders, created.FullPath);
        if (vm is null) return;
        vm.EditingName = vm.Name;
        vm.IsRenaming = true;
    }

    [RelayCommand]
    private void CommitRenameFolder(NoteFolderViewModel folder)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(folder.EditingName) && folder.EditingName != folder.Name)
                folder.UpdateFolder(_vaultService.RenameManagedFolder(folder.FullPath, folder.EditingName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            NotifyVaultWriteFailed(ex);
            return;
        }
        folder.IsRenaming = false;
        ReloadFolders();
        Reload();
    }

    [RelayCommand]
    private void DeleteFolder(NoteFolderViewModel folder)
    {
        FolderManager.Open(folder.FullPath, EffectiveRootPath);
        FolderManager.SelectOperationCommand.Execute("Delete");
    }

    private static bool IsDescendant(NoteFolderViewModel ancestor, NoteFolderViewModel node)
    {
        foreach (var child in ancestor.Children)
        {
            if (child == node || IsDescendant(child, node)) return true;
        }
        return false;
    }

    [RelayCommand]
    private void CommitRenameNote(NoteCardViewModel card)
    {
        if (!string.IsNullOrWhiteSpace(card.EditingName) && card.EditingName != card.Title)
        {
            var updated = RenameNoteFile(card.Note, card.EditingName);
            if (updated is not null) card.UpdateNote(updated);
        }
        card.IsRenaming = false;
        Reload();
    }

    /// <summary>Renombra el archivo de una nota y deja al día todo lo que dependía de su ruta anterior:
    /// los enlaces de tarjetas Kanban, el aviso de colisión de nombre y la pestaña que la tuviera abierta.
    /// Compartido por el renombrado en línea de la rejilla (<see cref="CommitRenameNote"/>) y el del árbol
    /// de la vista simplificada (<c>CommitRenameTreeItem</c>), para que las dos vistas se comporten igual
    /// en vez de tener cada una su propia copia de estos cuatro pasos. Devuelve null si la escritura
    /// falló — en ese caso ya se ha notificado al usuario.</summary>
    private NoteFile? RenameNoteFile(NoteFile note, string newName)
    {
        var oldPath = note.FullPath;
        var editorBeforeRename = OpenEditors.FirstOrDefault(e => VaultService.PathsEqual(e.Note.FullPath, oldPath));
        if (editorBeforeRename is not null && !editorBeforeRename.PrepareFileTransfer()) return null;
        NoteFile updated;
        try
        {
            updated = _vaultService.RenameNote(note, newName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            NotifyVaultWriteFailed(ex);
            return null;
        }

        _kanbanService?.RelinkNotePath(oldPath, updated.FullPath);
        NotifyRenameCollisionIfAny(newName, updated);

        // Keep an already-open tab for this note in sync — otherwise it'd keep pointing at the
        // file's old path/name after the rename happens from the grid instead of the tab itself.
        editorBeforeRename?.SyncRenamedNote(updated);

        return updated;
    }

    /// <summary>A rename to an already-taken name gets a numeric suffix instead of silently doing nothing
    /// (see <see cref="VaultService.RenameNote"/>) — surfaces that here so the user knows the note didn't
    /// end up with the exact name they typed (docs/analisis-proyecto/roadmap.md, Fase 5).</summary>
    private void NotifyRenameCollisionIfAny(string requestedTitle, NoteFile updated)
    {
        var finalName = Path.GetFileNameWithoutExtension(updated.FullPath);
        if (string.Equals(finalName, requestedTitle, StringComparison.Ordinal)) return;

        _notificationService?.PushLocalized(
            LocalizedTextFormatter.Format("Notification_NoteRenameCollision_Title"),
            LocalizedTextFormatter.Format("Notification_NoteRenameCollision_Message", finalName),
            NotificationSeverity.Info);
    }

    // ===================== Delete confirmation dialog =====================
    // análisis alfa-3 §4.5 — "preguntar antes de borrar" se saltaba en silencio para Notas, a
    // diferencia de Hábitos/Polar/Skills/Kanban/Calendario, que sí lo respetan.

    [RelayCommand]
    private void RequestDeleteNote(NoteCardViewModel card)
    {
        if (_settingsService?.Settings.ConfirmBeforeDelete ?? true) NotePendingDelete = card;
        else DeleteNote(card);
    }

    [RelayCommand]
    private void CancelDeleteNote() => NotePendingDelete = null;

    [RelayCommand]
    private void ConfirmDeleteNote()
    {
        if (NotePendingDelete is not { } card) return;
        DeleteNote(card);
        NotePendingDelete = null;
    }

    /// <summary>El aviso de enlaces rotos del último borrado, que se calcula en segundo plano.</summary>
    public Task PendingDeleteWarning { get; private set; } = Task.CompletedTask;

    private void DeleteNote(NoteCardViewModel card)
    {
        PendingDeleteWarning = EditorBacklinksService.WarnIfDeletingLeavesBrokenLinksAsync(_vaultService, _notificationService, card.Note);
        _vaultService.DeleteNote(card.Note);
        RemoveListedCard(card.Note.FullPath);

        var openEditor = OpenEditors.FirstOrDefault(e =>
            VaultService.PathsEqual(e.Note.FullPath, card.Note.FullPath));
        if (openEditor is not null) CloseEditor(openEditor); // also reloads
        else Reload();
    }

    public void MoveNoteToFolder(NoteCardViewModel card, string destinationFolderPath)
    {
        var currentFolderPath = Path.GetDirectoryName(card.Note.FullPath);
        if (currentFolderPath is not null && VaultService.PathsEqual(currentFolderPath, destinationFolderPath)) return;

        var oldPath = card.Note.FullPath;
        try
        {
            var editor = OpenEditors.FirstOrDefault(e => VaultService.PathsEqual(e.Note.FullPath, oldPath));
            if (editor is not null && !editor.PrepareFileTransfer()) return;
            var moved = _vaultService.TransferNote(card.Note, destinationFolderPath, cut: true);
            editor?.SyncTransferredNote(moved);
            card.UpdateNote(moved);
            _kanbanService?.RelinkNotePath(oldPath, moved.FullPath);
            PersistOpenTabs();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            NotifyVaultWriteFailed(ex);
            return;
        }

        Reload();
    }
}
