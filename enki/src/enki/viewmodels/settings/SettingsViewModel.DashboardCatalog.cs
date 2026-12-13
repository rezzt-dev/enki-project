using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Ajustes › Inicio: selección de widgets. La lista única de treinta filas con interruptor se parte
/// en dos superficies que leen la misma <see cref="DashboardSections"/> (no hay un segundo almacén):
/// <list type="bullet">
/// <item><see cref="ActiveDashboardSections"/>: lo que está en el panel, en su orden, para reordenar o quitar.</item>
/// <item><see cref="DashboardCatalogGroups"/>: lo que se puede añadir, agrupado por la sección a la que
/// acompaña cada widget, con su tamaño por defecto y una vista previa.</item>
/// </list>
/// La vista previa (<see cref="DashboardWidgetPreview"/>) pinta el widget real con los datos del vault a
/// través del <see cref="DashboardPreviewSource"/>. El editor de la cuadrícula personalizada no se toca.</summary>
public sealed partial class SettingsViewModel
{
    /// <summary>Columnas de la rejilla de referencia de la vista previa: la de las plantillas y la que trae
    /// la cuadrícula personalizada por defecto.</summary>
    private const int PreviewGridColumns = Services.DashboardLayoutEngine.DefaultColumns;

    /// <summary>Ancho del contenido del Dashboard con el ajuste por defecto ("Normal") y separación entre
    /// columnas del panel real (<c>DashboardView.axaml</c>): con ellos la vista previa pinta el widget a los
    /// píxeles que tendría en el panel, no a una escala inventada.</summary>
    private const double PreviewContentWidth = 1200;
    private const double PreviewColumnSpacing = 24;

    /// <summary>El Dashboard real, del que la vista previa toma plantillas y datos. Lo asigna la composición
    /// de <see cref="MainWindowViewModel"/>; sin él (tests, uso aislado) la ventana enseña solo la ficha.</summary>
    public DashboardViewModel? DashboardPreviewSource { get; set; }

    /// <summary>Secciones visibles en el panel, en su orden.</summary>
    public ObservableCollection<DashboardSectionConfigViewModel> ActiveDashboardSections { get; } = [];

    /// <summary>Secciones y widgets que no están en el panel, agrupados por familia.</summary>
    public ObservableCollection<DashboardCatalogGroupViewModel> DashboardCatalogGroups { get; } = [];

    public bool HasDashboardCatalogItems => DashboardCatalogGroups.Count > 0;

    /// <summary>"20 disponibles" en la cabecera del catálogo.</summary>
    [ObservableProperty]
    private string _dashboardCatalogSummary = string.Empty;

    /// <summary>Widget abierto en la ventana de vista previa, o <see langword="null"/> si está cerrada.</summary>
    [ObservableProperty]
    private DashboardWidgetPreviewViewModel? _dashboardWidgetPreview;

    public bool IsDashboardWidgetPreviewOpen => DashboardWidgetPreview is not null;

    partial void OnDashboardWidgetPreviewChanged(DashboardWidgetPreviewViewModel? value) =>
        OnPropertyChanged(nameof(IsDashboardWidgetPreviewOpen));

    /// <summary>Recalcula la lista activa y el catálogo a partir de <see cref="DashboardSections"/>. Se llama
    /// desde <see cref="RefreshDashboardSummary"/>, que ya corre tras cada cambio de orden o visibilidad.</summary>
    private void RefreshDashboardCatalog()
    {
        var active = DashboardSections.Where(s => s.IsVisible).ToList();
        if (!ActiveDashboardSections.SequenceEqual(active))
        {
            ActiveDashboardSections.Clear();
            foreach (var section in active) ActiveDashboardSections.Add(section);
        }

        for (var i = 0; i < active.Count; i++)
        {
            active[i].VisiblePosition = i + 1;
            active[i].IsFirstVisible = i == 0;
            active[i].IsLastVisible = i == active.Count - 1;
        }

        // Una familia por sección de siempre, en el orden por defecto del panel; dentro, la propia sección
        // (si está oculta) y después sus widgets, en el orden del catálogo.
        var hidden = DashboardSections.Where(s => !s.IsVisible).ToList();
        DashboardCatalogGroups.Clear();
        foreach (var family in Services.DashboardLayoutEngine.DefaultSectionOrder)
        {
            var items = hidden
                .Where(s => Services.DashboardLayoutEngine.FamilyOf(s.Key) == family)
                .OrderBy(s => Services.DashboardLayoutEngine.IsOptional(s.Key))
                .ThenBy(s => IndexOfKey(s.Key))
                .ToList();
            if (items.Count == 0) continue;

            DashboardCatalogGroups.Add(new DashboardCatalogGroupViewModel
            {
                Key = family,
                Title = LocalizationService.Instance[$"DashboardSection_{family}"],
                Icon = DashboardSectionIcons.TryGetValue(family, out var icon) ? icon : MaterialIconKind.ViewDashboardOutline,
                Items = new ObservableCollection<DashboardSectionConfigViewModel>(items)
            });
        }

        OnPropertyChanged(nameof(HasDashboardCatalogItems));
        DashboardCatalogSummary = string.Format(CultureInfo.CurrentCulture,
            LocalizationService.Instance["Settings_Dashboard_Catalog_Count"], hidden.Count);

        DashboardWidgetPreview?.Refresh();
    }

    private static int IndexOfKey(string key)
    {
        var index = Services.DashboardLayoutEngine.AllSectionKeys.ToList().IndexOf(key);
        return index < 0 ? int.MaxValue : index;
    }

    /// <summary>Orden en el que la vista previa recorre los widgets con ‹ ›: el mismo de la página, de
    /// arriba abajo — primero lo que está en el panel, luego el catálogo.</summary>
    private List<DashboardSectionConfigViewModel> PreviewBrowseOrder() =>
        ActiveDashboardSections.Concat(DashboardCatalogGroups.SelectMany(g => g.Items)).ToList();

    /// <summary>Sube una sección visible por encima de la visible anterior, saltando las ocultas que haya
    /// entre ambas en el orden guardado.</summary>
    [RelayCommand]
    private void MoveActiveDashboardSectionUp(string key)
    {
        var index = ActiveDashboardSections.ToList().FindIndex(s => s.Key == key);
        if (index <= 0) return;
        MoveDashboardSection(key, ActiveDashboardSections[index - 1].Key);
    }

    /// <summary>Baja una sección visible por debajo de la visible siguiente. Mover detrás de una fila es
    /// mover la siguiente delante de esta: así se reutiliza <see cref="MoveDashboardSection"/> sin más.</summary>
    [RelayCommand]
    private void MoveActiveDashboardSectionDown(string key)
    {
        var index = ActiveDashboardSections.ToList().FindIndex(s => s.Key == key);
        if (index < 0 || index >= ActiveDashboardSections.Count - 1) return;
        MoveDashboardSection(ActiveDashboardSections[index + 1].Key, key);
    }

    [RelayCommand]
    private void OpenDashboardWidgetPreview(string key) => ShowDashboardWidgetPreview(key);

    [RelayCommand]
    private void CloseDashboardWidgetPreview()
    {
        DashboardWidgetPreview = null;
        DashboardPreviewSource?.EndWidgetPreview();
    }

    [RelayCommand]
    private void ShowPreviousDashboardWidgetPreview() => StepDashboardWidgetPreview(-1);

    [RelayCommand]
    private void ShowNextDashboardWidgetPreview() => StepDashboardWidgetPreview(1);

    /// <summary>Añade o quita del panel el widget abierto en la vista previa, sin cerrarla: así se puede
    /// probar uno, añadirlo y pasar al siguiente.</summary>
    [RelayCommand]
    private void ToggleDashboardWidgetFromPreview()
    {
        if (DashboardWidgetPreview is not { } preview) return;
        ToggleDashboardSectionVisibility(preview.Key);
    }

    private void StepDashboardWidgetPreview(int delta)
    {
        if (DashboardWidgetPreview is not { } current) return;
        var order = PreviewBrowseOrder();
        if (order.Count == 0) return;
        var index = order.FindIndex(s => s.Key == current.Key);
        var next = order[((index < 0 ? 0 : index + delta) % order.Count + order.Count) % order.Count];
        ShowDashboardWidgetPreview(next.Key);
    }

    private void ShowDashboardWidgetPreview(string key)
    {
        var config = DashboardSections.FirstOrDefault(s => s.Key == key);
        if (config is null) return;

        var span = config.DefaultColumnSpan;
        var columnWidth = (PreviewContentWidth - (PreviewGridColumns - 1) * PreviewColumnSpacing) / PreviewGridColumns;
        DashboardWidgetPreview = new DashboardWidgetPreviewViewModel(this, config)
        {
            Section = DashboardPreviewSource?.BeginWidgetPreview(key),
            IsAvailable = DashboardPreviewSource?.IsWidgetAvailable(key) ?? true,
            PreviewWidth = span * columnWidth + (span - 1) * PreviewColumnSpacing,
            SizeDescription = string.Format(CultureInfo.CurrentCulture,
                LocalizationService.Instance["Settings_Dashboard_WidgetPreview_Size"],
                config.DefaultSizeLabel, span, PreviewGridColumns),
            Cells = Enumerable.Range(0, PreviewGridColumns).Select(i => i < span).ToList()
        };
    }

    /// <summary>"3 de 30" en la ventana de vista previa.</summary>
    internal string DescribePreviewPosition(string key)
    {
        var order = PreviewBrowseOrder();
        var index = order.FindIndex(s => s.Key == key);
        return string.Format(CultureInfo.CurrentCulture,
            LocalizationService.Instance["Settings_Dashboard_WidgetPreview_Counter"],
            index < 0 ? 1 : index + 1, order.Count);
    }
}

/// <summary>Un grupo del catálogo de Ajustes › Inicio: la sección de siempre y sus widgets complementarios
/// que no están en el panel.</summary>
public sealed class DashboardCatalogGroupViewModel
{
    public required string Key { get; init; }

    public required string Title { get; init; }

    public required MaterialIconKind Icon { get; init; }

    public required ObservableCollection<DashboardSectionConfigViewModel> Items { get; init; }

    public string CountLabel => Items.Count.ToString(CultureInfo.CurrentCulture);
}

/// <summary>Estado de la ventana de vista previa de un widget: la ficha (<see cref="Config"/>), la sección
/// real que se pinta (<see cref="Section"/>) y la geometría por defecto con la que se colocaría.</summary>
public sealed partial class DashboardWidgetPreviewViewModel : ObservableObject
{
    private readonly SettingsViewModel _owner;

    public DashboardWidgetPreviewViewModel(SettingsViewModel owner, DashboardSectionConfigViewModel config)
    {
        _owner = owner;
        Config = config;
        Refresh();
    }

    public DashboardSectionConfigViewModel Config { get; }

    public string Key => Config.Key;

    /// <summary>Sección real que pinta <see cref="Views.DashboardWidgetPreviewHost"/>; <see langword="null"/>
    /// sin Dashboard enlazado.</summary>
    public DashboardSectionViewModel? Section { get; init; }

    public DashboardViewModel? Dashboard => _owner.DashboardPreviewSource;

    public bool HasSection => Section is not null && Dashboard is not null;

    /// <summary>Si el módulo del que depende el widget está activo.</summary>
    public bool IsAvailable { get; init; } = true;

    /// <summary>Ancho en píxeles que tendría la ficha en el panel con el ancho de contenido por defecto.</summary>
    public double PreviewWidth { get; init; }

    /// <summary>"Tamaño por defecto: 2 × 1 · ocupa 2 de 6 columnas".</summary>
    public string SizeDescription { get; init; } = string.Empty;

    /// <summary>Regla de columnas bajo el título: <see langword="true"/> en las que ocupa la ficha.</summary>
    public IReadOnlyList<bool> Cells { get; init; } = [];

    [ObservableProperty]
    private bool _isOnDashboard;

    [ObservableProperty]
    private string _positionLabel = string.Empty;

    /// <summary>Vuelve a leer lo que cambia mientras la ventana está abierta: si está en el panel y en qué
    /// posición del recorrido cae.</summary>
    public void Refresh()
    {
        // Por clave y no por Config: si Ajustes reconstruye la lista con la ventana abierta (cambio de idioma
        // o de vault), la ficha guardada aquí ya no es la que cambia.
        IsOnDashboard = _owner.DashboardSections.FirstOrDefault(s => s.Key == Config.Key)?.IsVisible ?? Config.IsVisible;
        PositionLabel = _owner.DescribePreviewPosition(Config.Key);
    }
}
