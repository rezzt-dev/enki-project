using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using enki.Localization;
using enki.Models;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Row in the lists sidebar of the "Gestión de tareas" view.</summary>
public sealed partial class PolarTaskListItemViewModel : ObservableObject
{
    public PolarTaskList List { get; }

    public string Id => List.Id;
    public string Title => List.Title;
    public MaterialIconKind IconKind => PolarIconMap.Resolve(List.Icon);
    public bool IsDependencyChain => List.IsDependencyChain;

    [ObservableProperty]
    private int _taskCount;

    [ObservableProperty]
    private int _pendingCount;

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Solo lo que queda por hacer. El antiguo «5/54» (pendientes/total) se leía como
    /// «5 hechas de 54», justo al revés, y ocupaba el ancho que necesita el nombre de la lista. El total
    /// sigue disponible en <see cref="ProgressLabel"/> (ayuda contextual y nombre accesible).</summary>
    public string BadgeLabel => PendingCount.ToString(CultureInfo.CurrentCulture);

    /// <summary>El contador solo se pinta si queda algo pendiente: una lista terminada enseña el check
    /// (<see cref="IsFullyDone"/>) y una lista vacía no enseña nada, en vez de un «0» que compite con las
    /// listas que sí piden atención.</summary>
    public bool HasPendingBadge => PendingCount > 0;

    public bool IsFullyDone => TaskCount > 0 && PendingCount == 0;

    /// <summary>«4 de 8 tareas pendientes», «Todas las tareas completadas» o «No hay tareas en esta
    /// lista». Se recrea con la fila en <see cref="PolarTaskManagementViewModel.Reload"/>.</summary>
    public string ProgressLabel => TaskCount == 0
        ? LocalizationService.Instance["Kanban_Tasks_EmptyTitle"]
        : IsFullyDone
            ? LocalizationService.Instance["Kanban_TaskList_AllDoneTooltip"]
            : Plural.Get("Polar_List_Progress", TaskCount, PendingCount, TaskCount);

    /// <summary>Nombre para el lector de pantalla: el botón de la fila solo contiene una rejilla, así que
    /// sin esto se anunciaba vacío.</summary>
    public string AccessibleName => $"{Title}, {ProgressLabel}";

    public PolarTaskListItemViewModel(PolarTaskList list)
    {
        List = list;
    }

    partial void OnTaskCountChanged(int value) => RaiseCountLabels();

    partial void OnPendingCountChanged(int value) => RaiseCountLabels();

    private void RaiseCountLabels()
    {
        OnPropertyChanged(nameof(BadgeLabel));
        OnPropertyChanged(nameof(HasPendingBadge));
        OnPropertyChanged(nameof(IsFullyDone));
        OnPropertyChanged(nameof(ProgressLabel));
        OnPropertyChanged(nameof(AccessibleName));
    }

    public void RefreshFromModel()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(AccessibleName));
        OnPropertyChanged(nameof(IconKind));
        OnPropertyChanged(nameof(IsDependencyChain));
    }
}
