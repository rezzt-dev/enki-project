using System;
using System.Collections.Generic;
using Avalonia.Media;
using enki.Localization;
using enki.Models;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Una columna de las mini gráficas de barras del Dashboard (semana del calendario, ritmo del
/// tablero, ritmo de escritura): un día, su recuento y la altura ya calculada de su barra. La altura se fija
/// en píxeles contra <see cref="MaxBarHeight"/> en vez de un porcentaje porque Avalonia no reparte alturas
/// proporcionales dentro de una celda de rejilla sin un panel propio.</summary>
public sealed class DashboardDayBarViewModel
{
    /// <summary>Alto de la barra más alta de una serie.</summary>
    public const double MaxBarHeight = 52;

    /// <summary>Alto mínimo de una barra con valor: un día con una sola entrada debe verse, aunque el máximo
    /// de la serie sea mucho mayor.</summary>
    public const double MinVisibleBarHeight = 3;

    public required DateOnly Date { get; init; }

    /// <summary>Inicial o abreviatura del día de la semana en el idioma de la interfaz.</summary>
    public required string DayLabel { get; init; }

    public required int Count { get; init; }

    public required double BarHeight { get; init; }

    public bool IsToday { get; init; }

    /// <summary>El día tiene algo vencido (solo lo usa la semana del calendario).</summary>
    public bool HasAlert { get; init; }

    public string DayNumber => Date.Day.ToString(LocalizationService.Instance.CurrentCulture);

    public required string Tooltip { get; init; }

    /// <summary>Alto de la barra para <paramref name="count"/> en una serie cuyo máximo es
    /// <paramref name="max"/>. Cero sin valor; nunca por debajo de <see cref="MinVisibleBarHeight"/> con él.</summary>
    public static double HeightFor(int count, int max) => count <= 0 || max <= 0
        ? 0
        : Math.Max(MinVisibleBarHeight, MaxBarHeight * count / max);
}

/// <summary>Fila de una lista clasificada (etiquetas, notas centrales, composición del almacén, notas
/// olvidadas, borradores…): título, detalle, recuento y su peso relativo para la barra fina de debajo.</summary>
public sealed class DashboardRankItemViewModel
{
    public required string Title { get; init; }

    public string Detail { get; init; } = string.Empty;

    public bool HasDetail => !string.IsNullOrWhiteSpace(Detail);

    /// <summary>Texto corto de la derecha (recuento, antigüedad…).</summary>
    public string Value { get; init; } = string.Empty;

    /// <summary>0–100 para la barra fina; 0 la oculta.</summary>
    public double Percent { get; init; }

    public bool HasBar => Percent > 0;

    /// <summary>Color del punto y de la barra. Sin color propio se usa la tinta de la interfaz.</summary>
    public IBrush? ColorBrush { get; init; }

    public bool HasColor => ColorBrush is not null;

    public MaterialIconKind Icon { get; init; } = MaterialIconKind.NoteTextOutline;

    /// <summary>Nota que abre la fila, si abre alguna.</summary>
    public NoteFile? Note { get; init; }

    /// <summary>Ruta completa de la nota cuando la fila viene del grafo y aún no hay <see cref="NoteFile"/>:
    /// se resuelve al pulsar para no leer el disco por cada fila.</summary>
    public string? NotePath { get; init; }

    public bool CanOpen => Note is not null || !string.IsNullOrEmpty(NotePath);
}

/// <summary>Tablero Kanban en el widget «Tableros»: progreso propio de cada tablero, que la sección «Tareas
/// del tablero» no enseña porque suma todos los tableros del vault.</summary>
public sealed class DashboardBoardItemViewModel
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int Done { get; init; }
    public required int Total { get; init; }
    public required int InProgress { get; init; }
    public required int Overdue { get; init; }

    public int Open => Total - Done;

    public double ProgressPercent => Total > 0 ? 100.0 * Done / Total : 0;

    public string ProgressLabel => Total > 0 ? $"{Math.Round(ProgressPercent):0}%" : "—";

    public string CountsLabel => Plural.Get("Dashboard_Boards_OpenCount", Open, Open) +
                                 (InProgress > 0 ? " · " + Plural.Get("Dashboard_Boards_InProgressCount", InProgress, InProgress) : string.Empty);

    public bool HasOverdue => Overdue > 0;

    public string OverdueLabel => Plural.Get("Dashboard_Boards_OverdueCount", Overdue, Overdue);
}

/// <summary>Ficha del widget «Módulos»: un módulo de la aplicación con su cifra viva.</summary>
public sealed class DashboardModuleTileViewModel
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public required string Value { get; init; }
    public required string Detail { get; init; }
    public required MaterialIconKind Icon { get; init; }
    public required Action Open { get; init; }

    /// <summary>Módulo sin cifra propia (Estadísticas, Calendario): la mejorada enseña su detalle.</summary>
    public bool HasFigure => Value != "↗";

    /// <summary>Ayuda de la cifra; sin cifra, el detalle ya está escrito en la ficha.</summary>
    public string? FigureHint => HasFigure ? Detail : null;

    public string DetailSentence => Detail.Length == 0 ? Detail : char.ToUpper(Detail[0], LocalizationService.Instance.CurrentCulture) + Detail[1..];

    private CommunityToolkit.Mvvm.Input.RelayCommand? _openCommand;

    /// <summary>La ficha se abre a sí misma: cada una navega a una página distinta.</summary>
    public CommunityToolkit.Mvvm.Input.RelayCommand OpenCommand => _openCommand ??= new(() => Open());
}

/// <summary>Fila del widget «Rachas»: racha actual y mejor racha de un hábito.</summary>
public sealed class DashboardHabitStreakViewModel
{
    public required Habit Habit { get; init; }
    public string Name => Habit.Name;
    public required int Current { get; init; }
    public required int Best { get; init; }
    public required bool IsDoneToday { get; init; }

    /// <summary>Unidad de la racha: semanas para los hábitos semanales, días para el resto.</summary>
    public required bool IsWeekly { get; init; }

    public string CurrentLabel => Plural.Get(IsWeekly ? "Dashboard_HabitStreaks_Weeks" : "Dashboard_HabitStreaks_Days", Current, Current);

    public string BestLabel => string.Format(LocalizationService.Instance.CurrentCulture,
        LocalizationService.Instance["Dashboard_HabitStreaks_Best"], Best);

    /// <summary>0–100 de la racha actual sobre la mejor, para la barra.</summary>
    public double Percent => Best > 0 ? 100.0 * Current / Best : 0;

    public bool IsRecord => Current > 0 && Current >= Best;
}

/// <summary>Una celda de la matriz semanal de hábitos.</summary>
public sealed class DashboardHabitCellViewModel
{
    public required DateOnly Date { get; init; }
    public required bool IsDone { get; init; }
    public required bool IsApplicable { get; init; }
    public bool IsToday { get; init; }
    public bool IsMissed => IsApplicable && !IsDone && !IsToday;
    public required string Tooltip { get; init; }
}

/// <summary>Fila de la matriz semanal de hábitos: un hábito y sus siete últimos días.</summary>
public sealed class DashboardHabitWeekRowViewModel
{
    public required string Name { get; init; }
    public required IReadOnlyList<DashboardHabitCellViewModel> Days { get; init; }
    public required int Done { get; init; }
    public required int Applicable { get; init; }
    public string ScoreLabel => $"{Done}/{Applicable}";
}

/// <summary>Elemento del widget «Próximamente»: un elemento del calendario más la fecha a la que cae, que
/// «Hoy» no necesita porque todo lo suyo es de hoy o ya está vencido.</summary>
public sealed class DashboardUpcomingItemViewModel
{
    public required CalendarItemViewModel Item { get; init; }
    public required string DayLabel { get; init; }
    public required string TimeLabel { get; init; }
    public string Title => Item.Title;
    public string SourceLabel => Item.SourceLabel;
    public MaterialIconKind IconKind => Item.IconKind;
    public string LayerColorHex => Item.LayerColorHex;
}

/// <summary>Tarea pendiente de Polar en el widget «Polar».</summary>
public sealed class DashboardPolarTaskViewModel
{
    public required string Title { get; init; }
    public DateTime? DueDateUtc { get; init; }
    public bool HasDueDate => DueDateUtc is not null;
    public bool IsOverdue => DueDateUtc is { } due && KanbanCard.IsPastDue(due);
    public string DueLabel => DueDateUtc is { } due ? KanbanCard.FormatDueLabel(due) : string.Empty;
    public required int Priority { get; init; }
    public bool HasPriority => Priority > 0;
}

/// <summary>Vista guardada de Notas en el widget «Vistas guardadas».</summary>
public sealed class DashboardSavedViewViewModel
{
    public required string Name { get; init; }
    public required string Summary { get; init; }
}

/// <summary>Un día de la tira de notas diarias.</summary>
public sealed class DashboardDailyDotViewModel
{
    public required DateOnly Date { get; init; }
    public required string DayLabel { get; init; }
    public required bool HasNote { get; init; }
    public required bool IsToday { get; init; }
    public required string Tooltip { get; init; }
}
