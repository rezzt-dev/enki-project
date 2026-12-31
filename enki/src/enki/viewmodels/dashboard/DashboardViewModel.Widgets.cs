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

/// <summary>Widgets complementarios del Dashboard (dos por sección, ver
/// <see cref="DashboardLayoutEngine.OptionalSectionOrder"/>). Cada uno lee una faceta distinta de los mismos
/// servicios que ya usan las secciones de siempre — nunca un almacén nuevo — y solo se calcula si está a la
/// vista: un vault que no los activa no paga ni un recorrido de disco más.
///
/// Reparto del trabajo:
/// - En el hilo de la interfaz, en cada <see cref="Reload"/>: lo que ya está en memoria (calendario, tablero,
///   Polar, hábitos, avisos, vistas guardadas).
/// - En el recorrido de fondo del resumen del vault (<see cref="ReadVaultOverview"/>): lo que lee el disco
///   (todas las notas, notas diarias, tipos de archivo).
/// - Con el grafo global (<see cref="LoadGraphAsync"/>): notas centrales y notas sin enlaces.</summary>
public sealed partial class DashboardViewModel
{
    // ===================== Acciones del shell =====================
    // Propiedades asignables en vez de parámetros del constructor, como IsModuleEnabled: los tests y el uso
    // aislado no necesitan cablearlas y, sin ellas, cada widget cae a una navegación sencilla.

    /// <summary>Abre (o crea) la nota diaria de hoy.</summary>
    public Action? OpenDailyNoteAction { get; set; }

    /// <summary>Abre la captura rápida global.</summary>
    public Action? OpenQuickCaptureAction { get; set; }

    /// <summary>Abre el editor de un hábito nuevo en la página Hábitos.</summary>
    public Action? NewHabitAction { get; set; }

    /// <summary>Navega a una página cualquiera del shell (widget «Módulos», etiquetas…).</summary>
    public Action<AppPage>? NavigateToPageAction { get; set; }

    /// <summary>Abre un tablero Kanban concreto por su id.</summary>
    public Action<string>? OpenKanbanBoardAction { get; set; }

    /// <summary>Abre en Notas una sesión por su id; null son las notas sueltas del almacén.</summary>
    public Action<string?>? OpenSessionAction { get; set; }

    /// <summary>Abre el detalle de una tarjeta Kanban por su id.</summary>
    public Action<string>? OpenKanbanCardAction { get; set; }

    /// <summary>Abre el calendario en una fecha, con la vista que tenga elegida.</summary>
    public Action<DateOnly>? OpenCalendarDayAction { get; set; }

    /// <summary>Aplica en Notas una vista guardada por su nombre.</summary>
    public Action<string>? ApplySavedViewAction { get; set; }

    // ===================== Límites =====================

    private const int WeekDays = 7;
    private const int UpcomingWindowDays = 14;
    private const int MaxUpcomingItems = 6;
    private const int TrendDays = 14;
    private const int MaxRankRows = 8;
    private const int MaxShortListRows = 6;
    private const int MaxHabitRows = 5;

    /// <summary>Por debajo de estas palabras una nota cuenta como borrador.</summary>
    public const int DraftWordThreshold = 60;

    /// <summary>Qué widgets que leen el disco están a la vista. Se calcula en el hilo de la interfaz (consulta
    /// ajustes y módulos activos) y viaja al recorrido de fondo, que solo lee lo que alguien va a pintar.</summary>
    private sealed record WidgetNeeds(bool AllNotes, bool DailyNotes, bool FileKinds, bool Rediscover);

    private WidgetNeeds ComputeWidgetNeeds() => new(
        AllNotes: IsKeyShown("VaultTags") || IsKeyShown("Writing") || IsKeyShown("Forgotten") || IsKeyShown("Drafts"),
        DailyNotes: IsKeyShown("DailyNote"),
        FileKinds: IsKeyShown("VaultComposition"),
        Rediscover: IsRediscoverShown());

    /// <summary>Si <paramref name="key"/> está en el panel: visible según los ajustes del vault y con su
    /// módulo activo. Misma regla que <see cref="RebuildSections"/>.</summary>
    private bool IsKeyShown(string key)
    {
        var settings = _vaultSettingsService?.Settings;
        return IsSectionAvailable(key) &&
               (key == _previewKey ||
                DashboardLayoutEngine.IsShown(key, settings?.DashboardSectionOrder, settings?.DashboardHiddenSections));
    }

    private static CultureInfo UiCulture => LocalizationService.Instance.CurrentCulture;

    private static string ShortDayName(DateOnly date)
    {
        var name = UiCulture.DateTimeFormat.ShortestDayNames[(int)date.DayOfWeek];
        // La predeterminada lo pone en mayúsculas al pintar; la mejorada no usa mayúsculas sostenidas.
        return DesignText.Caps ? name : DesignText.Day(name, UiCulture);
    }

    // ===================== Accesos: crear y módulos =====================

    /// <summary>Hay una nota diaria que abrir: con la acción cableada y el módulo Notas activo.</summary>
    public bool CanOpenDailyNote => OpenDailyNoteAction is not null && IsSectionAvailable("DailyNote");

    public bool CanQuickCapture => OpenQuickCaptureAction is not null;

    public bool CanCreateHabit => IsModuleEnabled?.Invoke("Habits") ?? true;

    public ObservableCollection<DashboardModuleTileViewModel> ModuleTiles { get; } = [];

    [RelayCommand]
    private void OpenDailyNote()
    {
        if (OpenDailyNoteAction is { } open) open();
        else _navigateToNotes();
    }

    [RelayCommand]
    private void OpenQuickCapture() => OpenQuickCaptureAction?.Invoke();

    [RelayCommand]
    private void NewHabit()
    {
        if (NewHabitAction is { } create) create();
        else _navigateToHabits();
    }

    [RelayCommand]
    private void OpenTagManager()
    {
        if (NavigateToPageAction is { } navigate) navigate(AppPage.TagManager);
        else _navigateToNotes();
    }

    [RelayCommand]
    private void OpenStatistics() => NavigateToPageAction?.Invoke(AppPage.Statistics);

    /// <summary>Fichas que enseña el widget «Módulos»: dos filas completas de la rejilla de tres columnas.</summary>
    public const int ModuleTileCount = 6;

    /// <summary>Fichas del widget «Módulos»: cada página principal con su cifra viva, sin los módulos
    /// desactivados. Complementa a «Accesos rápidos», que cubre avisos y ajustes. Las seis primeras son las
    /// principales; Etiquetas y Calendario van detrás como relevo, para que un módulo desactivado no deje un
    /// hueco en la rejilla y siempre haya <see cref="ModuleTileCount"/> fichas.</summary>
    private void RebuildModuleTiles()
    {
        ModuleTiles.Clear();
        if (!IsKeyShown("Modules")) return;
        var loc = LocalizationService.Instance;
        var habitsDone = TodayHabits.Count(h => h.IsDoneToday);

        void Add(string key, string valueText, string detail, MaterialIconKind icon, Action open)
        {
            if (ModuleTiles.Count >= ModuleTileCount) return;
            if (!(IsModuleEnabled?.Invoke(key) ?? true)) return;
            ModuleTiles.Add(new DashboardModuleTileViewModel
            {
                Key = key, Title = loc[$"Dashboard_Modules_{key}"], Value = valueText, Detail = detail, Icon = icon, Open = open
            });
        }

        Add("Notes", TotalNoteCount.ToString(UiCulture), Plural.Get("Dashboard_Modules_NotesDetail", TotalNoteCount, TotalNoteCount),
            MaterialIconKind.NoteTextOutline, _navigateToNotes);
        Add("Kanban", (PendingTaskCount + InProgressTaskCount).ToString(UiCulture),
            Plural.Get("Dashboard_Modules_KanbanDetail", PendingTaskCount + InProgressTaskCount, PendingTaskCount + InProgressTaskCount),
            MaterialIconKind.ViewColumnOutline, _navigateToKanban);
        Add("Sessions", SessionCount.ToString(UiCulture), Plural.Get("Dashboard_Modules_SessionsDetail", SessionCount, SessionCount),
            MaterialIconKind.SitemapOutline, _navigateToSessions);
        Add("Habits", TodayHabits.Count > 0 ? $"{habitsDone}/{TodayHabits.Count}" : "0",
            loc["Dashboard_Modules_HabitsDetail"], MaterialIconKind.ClipboardCheckOutline, _navigateToHabits);
        Add("Files", TotalFileCount.ToString(UiCulture), Plural.Get("Dashboard_Modules_FilesDetail", TotalFileCount, TotalFileCount),
            MaterialIconKind.FolderOutline, () => NavigateToPageAction?.Invoke(AppPage.Files));
        Add("Statistics", "↗", loc["Dashboard_Modules_StatisticsDetail"], MaterialIconKind.ChartLine,
            () => NavigateToPageAction?.Invoke(AppPage.Statistics));
        // Relevo: solo entran si alguno de los anteriores está desactivado.
        Add("TagManager", DistinctTagCount.ToString(UiCulture),
            Plural.Get("Dashboard_Modules_TagManagerDetail", DistinctTagCount, DistinctTagCount),
            MaterialIconKind.TagMultipleOutline, OpenTagManager);
        Add("Calendar", "↗", loc["Dashboard_Modules_CalendarDetail"], MaterialIconKind.CalendarMonthOutline,
            _navigateToCalendar);
    }

    // ===================== Calendario: semana y próximamente =====================

    public ObservableCollection<DashboardDayBarViewModel> WeekBars { get; } = [];

    public ObservableCollection<DashboardUpcomingItemViewModel> UpcomingItems { get; } = [];

    [ObservableProperty]
    private int _weekItemCount;

    public string WeekSummaryLabel => Plural.Get("Dashboard_Week_Summary", WeekItemCount, WeekItemCount);

    partial void OnWeekItemCountChanged(int value) => OnPropertyChanged(nameof(WeekSummaryLabel));

    public bool HasUpcomingItems => UpcomingItems.Count > 0;

    /// <summary>Los siete días desde hoy y lo que llega después de hoy. «Hoy» ya cubre lo de hoy y lo
    /// vencido; aquí se mira hacia delante, incluidas las repeticiones futuras de lo recurrente, que es lo
    /// que hace falta para planificar la semana.</summary>
    private void LoadCalendarWidgets()
    {
        WeekBars.Clear();
        UpcomingItems.Clear();
        var showWeek = IsKeyShown("Week");
        var showUpcoming = IsKeyShown("Upcoming");
        if (!showWeek && !showUpcoming)
        {
            OnPropertyChanged(nameof(HasUpcomingItems));
            return;
        }

        var today = DateTime.Today;
        var items = _calendarAggregationService
            .BuildItems(today.ToUniversalTime(), today.AddDays(UpcomingWindowDays + 1).ToUniversalTime(), includeGhostOccurrences: true)
            .Where(i => !i.IsCompleted && !i.IsOpeningMilestone)
            .ToList();

        if (showWeek)
        {
            var overdueToday = TodayItems.Count(i => i.MomentLocal.Date < today);
            var perDay = Enumerable.Range(0, WeekDays)
                .Select(offset => today.AddDays(offset))
                .Select(day => (Day: day, Count: items.Count(i => i.MomentLocal.Date == day)))
                .ToList();
            var max = perDay.Max(d => d.Count);
            foreach (var (day, count) in perDay)
            {
                var date = DateOnly.FromDateTime(day);
                WeekBars.Add(new DashboardDayBarViewModel
                {
                    Date = date,
                    DayLabel = ShortDayName(date),
                    Count = count,
                    BarHeight = DashboardDayBarViewModel.HeightFor(count, max),
                    IsToday = day == today,
                    HasAlert = day == today && overdueToday > 0,
                    Tooltip = day.ToString("D", UiCulture) + " · " + Plural.Get("Dashboard_Week_DayCount", count, count)
                });
            }
            WeekItemCount = perDay.Sum(d => d.Count);
        }

        if (showUpcoming)
        {
            foreach (var item in items.Where(i => i.MomentLocal.Date > today).OrderBy(i => i.MomentLocal).Take(MaxUpcomingItems))
            {
                UpcomingItems.Add(new DashboardUpcomingItemViewModel
                {
                    Item = item,
                    DayLabel = item.MomentLocal.ToString("ddd d", UiCulture),
                    TimeLabel = item.IsAllDay ? string.Empty : item.TimeLabel
                });
            }
        }
        OnPropertyChanged(nameof(HasUpcomingItems));
    }

    // ===================== Almacén: etiquetas y composición =====================

    public ObservableCollection<DashboardRankItemViewModel> TopTags { get; } = [];

    public ObservableCollection<DashboardRankItemViewModel> FileComposition { get; } = [];

    [ObservableProperty]
    private int _distinctTagCount;

    [ObservableProperty]
    private int _untaggedNoteCount;

    public bool HasTopTags => TopTags.Count > 0;

    public bool HasFileComposition => FileComposition.Count > 0;

    public string TagsSummaryLabel =>
        Plural.Get("Dashboard_VaultTags_Distinct", DistinctTagCount, DistinctTagCount) + " · " +
        Plural.Get("Dashboard_VaultTags_Untagged", UntaggedNoteCount, UntaggedNoteCount);

    partial void OnDistinctTagCountChanged(int value) => OnPropertyChanged(nameof(TagsSummaryLabel));

    partial void OnUntaggedNoteCountChanged(int value) => OnPropertyChanged(nameof(TagsSummaryLabel));

    private void ApplyTagWidget(List<NoteFile>? notes)
    {
        TopTags.Clear();
        if (notes is null)
        {
            OnPropertyChanged(nameof(HasTopTags));
            return;
        }

        var counts = notes
            .SelectMany(n => n.Tags.Select(t => t.Trim().TrimStart('#')).Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase))
            .GroupBy(t => t, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Tag: g.Key.ToLower(UiCulture), Count: g.Count()))
            .OrderByDescending(t => t.Count)
            .ThenBy(t => t.Tag, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        DistinctTagCount = counts.Count;
        UntaggedNoteCount = notes.Count(n => n.Tags.Count == 0);
        var max = counts.Count > 0 ? counts[0].Count : 0;
        foreach (var (tag, count) in counts.Take(MaxRankRows))
        {
            TopTags.Add(new DashboardRankItemViewModel
            {
                Title = "#" + tag,
                Value = count.ToString(UiCulture),
                Percent = max > 0 ? 100.0 * count / max : 0,
                Icon = MaterialIconKind.TagOutline
            });
        }
        OnPropertyChanged(nameof(HasTopTags));
    }

    /// <summary>Orden y glifo de cada tipo en «Composición»: primero las notas, que son el contenido
    /// propio del vault, y luego los adjuntos de más a menos habituales.</summary>
    private static readonly (VaultFileKind Kind, string Key, MaterialIconKind Icon)[] CompositionKinds =
    [
        (VaultFileKind.Image, "Images", MaterialIconKind.ImageOutline),
        (VaultFileKind.Pdf, "Pdf", MaterialIconKind.FilePdfBox),
        (VaultFileKind.Audio, "Audio", MaterialIconKind.MusicNoteOutline),
        (VaultFileKind.Video, "Video", MaterialIconKind.MovieOpenOutline),
        (VaultFileKind.Code, "Code", MaterialIconKind.CodeBraces),
        (VaultFileKind.Other, "Other", MaterialIconKind.FileOutline)
    ];

    private void ApplyCompositionWidget(Dictionary<VaultFileKind, int>? kinds, int notes)
    {
        FileComposition.Clear();
        if (kinds is null)
        {
            OnPropertyChanged(nameof(HasFileComposition));
            return;
        }

        var rows = new List<(string Key, int Count, MaterialIconKind Icon)> { ("Notes", notes, MaterialIconKind.NoteTextOutline) };
        rows.AddRange(CompositionKinds.Select(k => (k.Key, kinds.GetValueOrDefault(k.Kind), k.Icon)));
        var total = rows.Sum(r => r.Count);
        foreach (var (key, count, icon) in rows.Where(r => r.Count > 0))
        {
            var percent = total > 0 ? 100.0 * count / total : 0;
            FileComposition.Add(new DashboardRankItemViewModel
            {
                Title = LocalizationService.Instance[$"Dashboard_VaultComposition_{key}"],
                Value = count.ToString(UiCulture),
                Detail = string.Format(UiCulture, "{0:0.#}%", percent),
                Percent = percent,
                Icon = icon
            });
        }
        OnPropertyChanged(nameof(HasFileComposition));
    }

    // ===================== Actividad: avisos y Polar =====================

    [ObservableProperty]
    private int _alertErrorCount;

    [ObservableProperty]
    private int _alertWarningCount;

    [ObservableProperty]
    private int _alertSuccessCount;

    [ObservableProperty]
    private int _alertInfoCount;

    /// <summary>Ventana de los recuentos por tipo de «Avisos».</summary>
    private static readonly TimeSpan AlertsWindow = TimeSpan.FromDays(7);

    public bool HasAlertsThisWeek => AlertErrorCount + AlertWarningCount + AlertSuccessCount + AlertInfoCount > 0;

    public string AlertsUnreadLabel => Plural.Get("Dashboard_Alerts_Unread", UnreadNotificationCount, UnreadNotificationCount);

    private void ReloadAlertCounts()
    {
        var since = DateTime.UtcNow - AlertsWindow;
        var recent = _notificationService.Notifications.Where(n => n.CreatedUtc >= since).ToList();
        AlertErrorCount = recent.Count(n => n.Severity == NotificationSeverity.Error);
        AlertWarningCount = recent.Count(n => n.Severity == NotificationSeverity.Warning);
        AlertSuccessCount = recent.Count(n => n.Severity == NotificationSeverity.Success);
        AlertInfoCount = recent.Count(n => n.Severity == NotificationSeverity.Info);
        OnPropertyChanged(nameof(HasAlertsThisWeek));
        OnPropertyChanged(nameof(AlertsUnreadLabel));
    }

    [RelayCommand]
    private void MarkAllNotificationsRead() => _notificationService.MarkAllAsRead();

    public ObservableCollection<DashboardPolarTaskViewModel> PolarTasks { get; } = [];

    public bool HasPolarTasks => PolarTasks.Count > 0;

    public bool ShowPolarEmpty => IsPolarLinked && !HasPolarTasks;

    partial void OnIsPolarLinkedChanged(bool value) => OnPropertyChanged(nameof(ShowPolarEmpty));

    /// <summary>Lo siguiente que pide Polar: vencidas primero, después por fecha y prioridad, y al final lo
    /// que no tiene fecha. «Actividad» solo da los totales.</summary>
    private void LoadPolarWidget()
    {
        PolarTasks.Clear();
        if (IsPolarLinked && IsKeyShown("Polar"))
        {
            foreach (var task in _polarTaskService.Store.Tasks
                         .Where(t => !t.IsDeleted && !t.Completed)
                         .OrderBy(t => t.DueDateUtc is null)
                         .ThenBy(t => t.DueDateUtc ?? DateTime.MaxValue)
                         .ThenByDescending(t => t.Priority)
                         .Take(MaxShortListRows))
                PolarTasks.Add(new DashboardPolarTaskViewModel { Title = task.Title, DueDateUtc = task.DueDateUtc, Priority = task.Priority });
        }
        OnPropertyChanged(nameof(HasPolarTasks));
        OnPropertyChanged(nameof(ShowPolarEmpty));
    }

    // ===================== Sesiones: notas centrales y sin enlaces =====================

    public ObservableCollection<DashboardRankItemViewModel> GraphHubs { get; } = [];

    public ObservableCollection<DashboardRankItemViewModel> GraphOrphans { get; } = [];

    public bool HasGraphHubs => GraphHubs.Count > 0;

    public bool HasGraphOrphans => GraphOrphans.Count > 0;

    public bool ShowGraphHubsEmpty => !IsGraphLoading && !HasGraphHubs;

    public bool ShowGraphOrphansEmpty => !IsGraphLoading && !HasGraphOrphans;

    partial void OnIsGraphLoadingChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowGraphHubsEmpty));
        OnPropertyChanged(nameof(ShowGraphOrphansEmpty));
    }

    /// <summary>Las notas con más conexiones (los «índices» del vault) y las que no tienen ninguna, sobre el
    /// mismo grafo global que resume «Sesiones». Las rutas se resuelven aquí, una vez por carga, contra la
    /// raíz del vault o la de cada sesión.</summary>
    private void RebuildGraphWidgets(SessionGraph graph)
    {
        GraphHubs.Clear();
        GraphOrphans.Clear();
        var showHubs = IsKeyShown("GraphHubs");
        var showOrphans = IsKeyShown("GraphOrphans");
        if (showHubs || showOrphans)
        {
            var roots = SessionRoots();

            DashboardRankItemViewModel Row(SessionGraphNode node, string value, double percent) => new()
            {
                Title = node.Title,
                Detail = node.SessionName,
                Value = value,
                Percent = percent,
                ColorBrush = SessionBreakdownItemViewModel.BrushFor(node.SessionId, node.SessionColor),
                NotePath = roots.TryGetValue(node.SessionId, out var root) ? Path.Combine(root, node.RelativePath) : null
            };

            if (showHubs)
            {
                var hubs = graph.Nodes.Where(n => n.ConnectionCount > 0)
                    .OrderByDescending(n => n.ConnectionCount)
                    .ThenBy(n => n.Title, StringComparer.CurrentCultureIgnoreCase)
                    .Take(MaxShortListRows)
                    .ToList();
                var max = hubs.Count > 0 ? hubs[0].ConnectionCount : 0;
                foreach (var node in hubs)
                    GraphHubs.Add(Row(node, Plural.Get("Dashboard_GraphHubs_Links", node.ConnectionCount, node.ConnectionCount),
                        max > 0 ? 100.0 * node.ConnectionCount / max : 0));
            }

            if (showOrphans)
            {
                foreach (var node in graph.Nodes.Where(n => n.ConnectionCount == 0)
                             .OrderBy(n => n.Title, StringComparer.CurrentCultureIgnoreCase)
                             .Take(MaxRankRows))
                    GraphOrphans.Add(Row(node, string.Empty, 0));
            }
        }

        OnPropertyChanged(nameof(HasGraphHubs));
        OnPropertyChanged(nameof(HasGraphOrphans));
        OnPropertyChanged(nameof(ShowGraphHubsEmpty));
        OnPropertyChanged(nameof(ShowGraphOrphansEmpty));
    }

    /// <summary>Raíz en disco de cada grupo del grafo: la del vault para las notas sueltas y la de cada
    /// sesión para las suyas.</summary>
    private Dictionary<string, string> SessionRoots()
    {
        var roots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [SessionGraph.RootGroupId] = _vaultService.VaultPath
        };
        try
        {
            foreach (var session in _sessionService.List()) roots[session.Id] = session.RootPath;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Warning("No se pudieron leer las sesiones para el panel", ex);
        }
        return roots;
    }

    [RelayCommand]
    private void OpenRankItem(DashboardRankItemViewModel? item)
    {
        if (item is null) return;
        var note = item.Note ?? (item.NotePath is { } path ? _vaultService.GetNote(path) : null);
        if (note is not null) _openNote(note);
        else if (item.NotePath is not null) _navigateToSessions();
    }

    // ===================== Tablero: tableros y ritmo =====================

    public ObservableCollection<DashboardBoardItemViewModel> BoardSummaries { get; } = [];

    public ObservableCollection<DashboardDayBarViewModel> ThroughputBars { get; } = [];

    [ObservableProperty]
    private int _completedThisWeek;

    [ObservableProperty]
    private int _completedLastWeek;

    public bool HasBoardSummaries => BoardSummaries.Count > 0;

    public bool HasThroughput => CompletedThisWeek + CompletedLastWeek > 0;

    public string ThroughputThisWeekLabel => Plural.Get("Dashboard_Throughput_ThisWeek", CompletedThisWeek, CompletedThisWeek);

    public string ThroughputLastWeekLabel => Plural.Get("Dashboard_Throughput_LastWeek", CompletedLastWeek, CompletedLastWeek);

    /// <summary>Flecha de tendencia de esta semana contra la anterior.</summary>
    public MaterialIconKind ThroughputTrendIcon => CompletedThisWeek > CompletedLastWeek ? MaterialIconKind.TrendingUp
        : CompletedThisWeek < CompletedLastWeek ? MaterialIconKind.TrendingDown
        : MaterialIconKind.TrendingNeutral;

    partial void OnCompletedThisWeekChanged(int value) => RaiseThroughputLabels();

    partial void OnCompletedLastWeekChanged(int value) => RaiseThroughputLabels();

    private void RaiseThroughputLabels()
    {
        OnPropertyChanged(nameof(ThroughputThisWeekLabel));
        OnPropertyChanged(nameof(ThroughputLastWeekLabel));
        OnPropertyChanged(nameof(ThroughputTrendIcon));
        OnPropertyChanged(nameof(HasThroughput));
    }

    private void LoadBoardWidgets()
    {
        BoardSummaries.Clear();
        if (IsKeyShown("Boards"))
        {
            foreach (var board in _kanbanService.Boards)
            {
                var cards = board.Columns.SelectMany(c => c.Cards.Where(card => card.ArchivedAtUtc is null).Select(card => (Column: c, Card: card))).ToList();
                var done = cards.Count(c => c.Column.Role == CoreColumnRole.Done);
                BoardSummaries.Add(new DashboardBoardItemViewModel
                {
                    Id = board.Id,
                    Name = board.Name,
                    Total = cards.Count,
                    Done = done,
                    InProgress = cards.Count(c => c.Column.Role == CoreColumnRole.InProgress),
                    Overdue = cards.Count(c => c.Column.Role != CoreColumnRole.Done && !c.Card.IsCompleted &&
                                               c.Card.DueDateUtc is { } due && KanbanCard.IsPastDue(due))
                });
            }
        }
        OnPropertyChanged(nameof(HasBoardSummaries));

        ThroughputBars.Clear();
        if (IsKeyShown("Throughput"))
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var completions = _kanbanService.AllColumns.SelectMany(c => c.Cards)
                .Where(c => c.CompletedAtUtc is not null)
                .Select(c => DateOnly.FromDateTime(c.CompletedAtUtc!.Value.ToLocalTime()))
                .Where(d => d > today.AddDays(-TrendDays) && d <= today)
                .ToList();
            FillTrend(ThroughputBars, completions, today, "Dashboard_Throughput_DayCount");
            CompletedThisWeek = completions.Count(d => d > today.AddDays(-WeekDays));
            CompletedLastWeek = completions.Count(d => d <= today.AddDays(-WeekDays));
        }
        RaiseThroughputLabels();
    }

    /// <summary>Rellena una serie de <see cref="TrendDays"/> barras terminada hoy con el recuento de
    /// <paramref name="dates"/> por día.</summary>
    private static void FillTrend(ObservableCollection<DashboardDayBarViewModel> target, IReadOnlyCollection<DateOnly> dates,
        DateOnly today, string tooltipKey)
    {
        target.Clear();
        var perDay = Enumerable.Range(0, TrendDays)
            .Select(i => today.AddDays(i - TrendDays + 1))
            .Select(day => (Day: day, Count: dates.Count(d => d == day)))
            .ToList();
        var max = perDay.Max(d => d.Count);
        foreach (var (day, count) in perDay)
        {
            target.Add(new DashboardDayBarViewModel
            {
                Date = day,
                DayLabel = ShortDayName(day),
                Count = count,
                BarHeight = DashboardDayBarViewModel.HeightFor(count, max),
                IsToday = day == today,
                Tooltip = day.ToString("D", UiCulture) + " · " + Plural.Get(tooltipKey, count, count)
            });
        }
    }

    [RelayCommand]
    private void OpenBoard(DashboardBoardItemViewModel? board)
    {
        if (board is not null && OpenKanbanBoardAction is { } open) open(board.Id);
        else _navigateToKanban();
    }

    // ===================== Notas: nota diaria y ritmo de escritura =====================

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTodayDailyNote))]
    private NoteCardViewModel? _todayDailyNote;

    public bool HasTodayDailyNote => TodayDailyNote is not null;

    public ObservableCollection<DashboardDailyDotViewModel> DailyNoteDots { get; } = [];

    [ObservableProperty]
    private int _dailyNotesThisWeek;

    public string DailyNotesWeekLabel => string.Format(UiCulture,
        LocalizationService.Instance["Dashboard_DailyNote_WeekScore"], DailyNotesThisWeek, WeekDays);

    partial void OnDailyNotesThisWeekChanged(int value) => OnPropertyChanged(nameof(DailyNotesWeekLabel));

    private void ApplyDailyNoteWidget(List<NoteFile>? rootNotes, NoteTemplate? template)
    {
        DailyNoteDots.Clear();
        if (rootNotes is null)
        {
            TodayDailyNote = null;
            DailyNotesThisWeek = 0;
            return;
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var byDay = new Dictionary<DateOnly, NoteFile>();
        foreach (var note in rootNotes)
            if (DailyNoteNaming.TryParseDate(note.FileNameWithoutExtension, template, out var date) &&
                date > today.AddDays(-WeekDays) && date <= today)
                byDay.TryAdd(date, note);

        for (var offset = WeekDays - 1; offset >= 0; offset--)
        {
            var date = today.AddDays(-offset);
            var has = byDay.ContainsKey(date);
            DailyNoteDots.Add(new DashboardDailyDotViewModel
            {
                Date = date,
                DayLabel = ShortDayName(date),
                HasNote = has,
                IsToday = offset == 0,
                Tooltip = date.ToString("D", UiCulture) + " · " + LocalizationService.Instance[has ? "Dashboard_DailyNote_DayDone" : "Dashboard_DailyNote_DayMissing"]
            });
        }
        DailyNotesThisWeek = byDay.Count;
        TodayDailyNote = byDay.TryGetValue(today, out var todayNote) ? new NoteCardViewModel(todayNote) : null;
    }

    [RelayCommand]
    private void OpenTodayDailyNote()
    {
        if (TodayDailyNote is { } note) _openNote(note.Note);
        else OpenDailyNote();
    }

    public ObservableCollection<DashboardDayBarViewModel> WritingBars { get; } = [];

    [ObservableProperty]
    private int _notesEditedThisWeek;

    [ObservableProperty]
    private int _vaultWordCount;

    public string WritingWeekLabel => Plural.Get("Dashboard_Writing_EditedThisWeek", NotesEditedThisWeek, NotesEditedThisWeek);

    public string WritingWordsLabel => Plural.Get("Dashboard_Writing_Words", VaultWordCount, VaultWordCount.ToString("N0", UiCulture));

    partial void OnNotesEditedThisWeekChanged(int value) => OnPropertyChanged(nameof(WritingWeekLabel));

    partial void OnVaultWordCountChanged(int value) => OnPropertyChanged(nameof(WritingWordsLabel));

    /// <summary>Notas editadas por día en las dos últimas semanas, por su fecha de última modificación: una
    /// nota editada varios días cuenta solo en el último, así que es un pulso de actividad y no un histórico
    /// (para eso está Estadísticas).</summary>
    private void ApplyWritingWidget(List<NoteFile>? notes)
    {
        WritingBars.Clear();
        if (notes is null) return;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var edited = notes.Select(n => DateOnly.FromDateTime(n.ModifiedUtc.ToLocalTime()))
            .Where(d => d > today.AddDays(-TrendDays) && d <= today)
            .ToList();
        FillTrend(WritingBars, edited, today, "Dashboard_Writing_DayCount");
        NotesEditedThisWeek = edited.Count(d => d > today.AddDays(-WeekDays));
        VaultWordCount = notes.Sum(n => n.WordCount);
    }

    // ===================== Hábitos: rachas y semana =====================

    public ObservableCollection<DashboardHabitStreakViewModel> HabitStreaks { get; } = [];

    public ObservableCollection<DashboardHabitWeekRowViewModel> HabitWeekRows { get; } = [];

    public ObservableCollection<string> HabitWeekDayLabels { get; } = [];

    [ObservableProperty]
    private int _habitWeekPercent;

    public bool HasHabitStreaks => HabitStreaks.Count > 0;

    public bool HasHabitWeekRows => HabitWeekRows.Count > 0;

    public string HabitWeekPercentLabel => string.Format(UiCulture,
        LocalizationService.Instance["Dashboard_HabitWeek_Percent"], HabitWeekPercent);

    partial void OnHabitWeekPercentChanged(int value) => OnPropertyChanged(nameof(HabitWeekPercentLabel));

    private void ReloadHabitWidgets()
    {
        HabitStreaks.Clear();
        HabitWeekRows.Clear();
        HabitWeekDayLabels.Clear();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var habits = _habitService.Store.Habits.Where(h => !h.Archived).OrderBy(h => h.CreatedUtc).ToList();

        if (IsKeyShown("HabitStreaks"))
        {
            foreach (var row in habits
                         .Select(h => (Habit: h, Streak: HabitService.Streak(h, today)))
                         .OrderByDescending(r => r.Streak.Current)
                         .ThenByDescending(r => r.Streak.Best)
                         .Take(MaxHabitRows))
            {
                HabitStreaks.Add(new DashboardHabitStreakViewModel
                {
                    Habit = row.Habit,
                    Current = row.Streak.Current,
                    Best = row.Streak.Best,
                    IsDoneToday = HabitService.IsCompleted(row.Habit, today),
                    IsWeekly = row.Habit.Frequency == HabitFrequency.Weekly
                });
            }
        }

        if (IsKeyShown("HabitWeek"))
        {
            var days = Enumerable.Range(0, WeekDays).Select(i => today.AddDays(i - WeekDays + 1)).ToList();
            foreach (var day in days) HabitWeekDayLabels.Add(ShortDayName(day));
            int done = 0, applicable = 0;
            foreach (var habit in habits.Take(MaxHabitRows))
            {
                var cells = days.Select(day => new DashboardHabitCellViewModel
                {
                    Date = day,
                    IsDone = HabitService.IsCompleted(habit, day),
                    IsApplicable = HabitService.IsApplicable(habit, day),
                    IsToday = day == today,
                    Tooltip = habit.Name + " · " + day.ToString("D", UiCulture)
                }).ToList();
                var rowApplicable = cells.Count(c => c.IsApplicable);
                var rowDone = cells.Count(c => c.IsApplicable && c.IsDone);
                done += rowDone;
                applicable += rowApplicable;
                HabitWeekRows.Add(new DashboardHabitWeekRowViewModel { Name = habit.Name, Days = cells, Done = rowDone, Applicable = rowApplicable });
            }
            HabitWeekPercent = applicable > 0 ? (int)Math.Round(100.0 * done / applicable) : 0;
        }

        OnPropertyChanged(nameof(HasHabitStreaks));
        OnPropertyChanged(nameof(HasHabitWeekRows));
    }

    // ===================== Fijados: búsquedas y vistas guardadas =====================

    public ObservableCollection<DashboardSavedViewViewModel> SavedViews { get; } = [];

    public bool HasSavedViews => SavedViews.Count > 0;

    private void LoadSavedViews()
    {
        SavedViews.Clear();
        if (IsKeyShown("SavedViews") && _vaultSettingsService?.Settings.NoteQueries is { } queries)
        {
            foreach (var query in queries.Where(q => q is not null && !string.IsNullOrWhiteSpace(q.Name)).Take(MaxRankRows))
                SavedViews.Add(new DashboardSavedViewViewModel { Name = query.Name, Summary = SummarizeQuery(query) });
        }
        OnPropertyChanged(nameof(HasSavedViews));

        // Las búsquedas guardadas cuentan en segundo plano; solo se piden si el widget está a la vista.
        if (IsKeyShown("SavedSearches")) Pinned?.SavedSearches?.RequestCounts();
    }

    /// <summary>Resumen legible de los criterios de una vista guardada: texto, etiquetas y propiedad.</summary>
    internal static string SummarizeQuery(NoteQuery query)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(query.Text)) parts.Add($"“{query.Text.Trim()}”");
        var tags = query.SelectedTags.Append(query.Tag)
            .Select(t => t?.Trim().TrimStart('#') ?? string.Empty)
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        parts.AddRange(tags.Select(t => "#" + t));
        if (!string.IsNullOrWhiteSpace(query.PropertyKey))
            parts.Add(string.IsNullOrWhiteSpace(query.PropertyValue) ? query.PropertyKey.Trim() : $"{query.PropertyKey.Trim()}: {query.PropertyValue.Trim()}");
        return parts.Count > 0 ? string.Join(" · ", parts) : LocalizationService.Instance["Dashboard_SavedViews_AllNotes"];
    }

    [RelayCommand]
    private void ApplySavedView(DashboardSavedViewViewModel? view)
    {
        if (view is null) return;
        if (ApplySavedViewAction is { } apply) apply(view.Name);
        else _navigateToNotes();
    }

    // ===================== Redescubrir: olvidadas y borradores =====================

    public ObservableCollection<DashboardRankItemViewModel> ForgottenNotes { get; } = [];

    public ObservableCollection<DashboardRankItemViewModel> DraftNotes { get; } = [];

    [ObservableProperty]
    private int _draftCount;

    public bool HasForgottenNotes => ForgottenNotes.Count > 0;

    public bool HasDraftNotes => DraftNotes.Count > 0;

    public string DraftCountLabel => Plural.Get("Dashboard_Drafts_Count", DraftCount, DraftCount);

    partial void OnDraftCountChanged(int value) => OnPropertyChanged(nameof(DraftCountLabel));

    /// <summary>Las notas que más tiempo llevan sin tocarse y las que se quedaron cortas. Las notas
    /// diarias no cuentan en ninguna de las dos: envejecen y se quedan cortas por diseño.</summary>
    private void ApplyRediscoverWidgets(List<NoteFile>? notes, NoteTemplate? template)
    {
        ForgottenNotes.Clear();
        DraftNotes.Clear();
        if (notes is not null)
        {
            var candidates = notes.Where(n => !DailyNoteNaming.TryParseDate(n.FileNameWithoutExtension, template, out _)).ToList();

            foreach (var note in candidates.OrderBy(n => n.ModifiedUtc).Take(MaxShortListRows))
                ForgottenNotes.Add(new DashboardRankItemViewModel
                {
                    Title = note.Title, Detail = Preview(note), Value = note.ModifiedLabel, Note = note, Icon = MaterialIconKind.History
                });

            var drafts = candidates.Where(n => n.WordCount < DraftWordThreshold).ToList();
            DraftCount = drafts.Count;
            foreach (var note in drafts.OrderByDescending(n => n.ModifiedUtc).Take(MaxShortListRows))
                DraftNotes.Add(new DashboardRankItemViewModel
                {
                    Title = note.Title,
                    Detail = note.ModifiedLabel,
                    Value = Plural.Get("Dashboard_Drafts_Words", note.WordCount, note.WordCount),
                    Percent = 100.0 * note.WordCount / DraftWordThreshold,
                    Note = note,
                    Icon = MaterialIconKind.FileDocumentEditOutline
                });
        }
        else DraftCount = 0;

        OnPropertyChanged(nameof(HasForgottenNotes));
        OnPropertyChanged(nameof(HasDraftNotes));
    }

    private static string Preview(NoteFile note) => string.IsNullOrWhiteSpace(note.Preview)
        ? LocalizationService.Instance["Notes_EmptyNotePreview"]
        : note.Preview;

    // ===================== Orquestación =====================

    /// <summary>Widgets que solo leen memoria: se recalculan en cada <see cref="Reload"/>.</summary>
    private void LoadInMemoryWidgets()
    {
        LoadCalendarWidgets();
        ReloadAlertCounts();
        LoadPolarWidget();
        LoadBoardWidgets();
        ReloadHabitWidgets();
        LoadSavedViews();
        RebuildModuleTiles();
        OnPropertyChanged(nameof(CanOpenDailyNote));
        OnPropertyChanged(nameof(CanQuickCapture));
        OnPropertyChanged(nameof(CanCreateHabit));
    }

    /// <summary>Widgets que dependen del recorrido de disco del resumen del vault.</summary>
    private void ApplyDiskWidgets(VaultOverview overview)
    {
        ApplyTagWidget(overview.AllNotes);
        ApplyWritingWidget(overview.AllNotes);
        ApplyRediscoverWidgets(overview.AllNotes, overview.DailyTemplate);
        ApplyDailyNoteWidget(overview.RootNotes, overview.DailyTemplate);
        ApplyCompositionWidget(overview.FileKinds, overview.Notes);
        RebuildModuleTiles();
    }
}
