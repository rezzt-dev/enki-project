using CommunityToolkit.Mvvm.ComponentModel;

namespace enki.ViewModels;

/// <summary>Base class for the configurable sections shown on the Dashboard. The concrete subtypes
/// exist only so <see cref="Views.DashboardView"/> can select a different XAML template per section
/// through Avalonia's typed <c>DataTemplate</c> mechanism.</summary>
public abstract partial class DashboardSectionViewModel : ObservableObject
{
    /// <summary>Stable key used for persistence and reordering — matches the values stored in
    /// <see cref="Models.VaultSettings.DashboardSectionOrder"/>.</summary>
    public required string Key { get; init; }

    /// <summary>Localized title shown in the settings list and, where applicable, the section header.
    /// Resolved from <see cref="LocalizationService"/> when the section is built.</summary>
    public required string Title { get; init; }

    /// <summary>La sección no gana nada con más alto (ver <c>DashboardGridPanel.KeepsHeight</c>).</summary>
    public bool KeepsHeight => Key == "QuickAccess";

    [ObservableProperty]
    private bool _isVisible = true;

    // ===================== Organización del panel (Grid.Row/Column/RowSpan/ColumnSpan) =====================
    // Set by DashboardViewModel.RebuildSections() from Services.DashboardLayoutEngine.Compute() — bound
    // in DashboardView.axaml's ItemsControl.ItemContainerTheme (targeting ContentPresenter) rather than
    // read here, since these only affect layout once the section is placed inside the Dashboard's own
    // Grid ItemsPanel.

    [ObservableProperty]
    private int _gridRow;

    [ObservableProperty]
    private int _gridColumn;

    [ObservableProperty]
    private int _gridRowSpan = 1;

    [ObservableProperty]
    private int _gridColumnSpan = Services.DashboardLayoutEngine.DefaultColumns;
}

public sealed partial class QuickAccessSectionViewModel : DashboardSectionViewModel;
public sealed partial class TodaySectionViewModel : DashboardSectionViewModel;
public sealed partial class VaultSectionViewModel : DashboardSectionViewModel;
public sealed partial class ActivitySectionViewModel : DashboardSectionViewModel;
public sealed partial class SessionsSectionViewModel : DashboardSectionViewModel;
public sealed partial class BoardTasksSectionViewModel : DashboardSectionViewModel;
public sealed partial class RecentNotesSectionViewModel : DashboardSectionViewModel;
public sealed partial class HabitsSectionViewModel : DashboardSectionViewModel;
public sealed partial class PinnedSectionViewModel : DashboardSectionViewModel;
public sealed partial class RediscoverSectionViewModel : DashboardSectionViewModel;

// ===================== Widgets complementarios =====================
// Dos por sección (ver Services.DashboardLayoutEngine.OptionalSectionOrder). Cada tipo existe solo para que
// DashboardView elija su plantilla; los datos viven en DashboardViewModel.Widgets.cs.

public sealed partial class QuickCreateSectionViewModel : DashboardSectionViewModel;
public sealed partial class ModulesSectionViewModel : DashboardSectionViewModel;
public sealed partial class WeekSectionViewModel : DashboardSectionViewModel;
public sealed partial class UpcomingSectionViewModel : DashboardSectionViewModel;
public sealed partial class VaultTagsSectionViewModel : DashboardSectionViewModel;
public sealed partial class VaultCompositionSectionViewModel : DashboardSectionViewModel;
public sealed partial class AlertsSectionViewModel : DashboardSectionViewModel;
public sealed partial class PolarSectionViewModel : DashboardSectionViewModel;
public sealed partial class GraphHubsSectionViewModel : DashboardSectionViewModel;
public sealed partial class GraphOrphansSectionViewModel : DashboardSectionViewModel;
public sealed partial class BoardsSectionViewModel : DashboardSectionViewModel;
public sealed partial class ThroughputSectionViewModel : DashboardSectionViewModel;
public sealed partial class DailyNoteSectionViewModel : DashboardSectionViewModel;
public sealed partial class WritingSectionViewModel : DashboardSectionViewModel;
public sealed partial class HabitStreaksSectionViewModel : DashboardSectionViewModel;
public sealed partial class HabitWeekSectionViewModel : DashboardSectionViewModel;
public sealed partial class SavedSearchesSectionViewModel : DashboardSectionViewModel;
public sealed partial class SavedViewsSectionViewModel : DashboardSectionViewModel;
public sealed partial class ForgottenSectionViewModel : DashboardSectionViewModel;
public sealed partial class DraftsSectionViewModel : DashboardSectionViewModel;
