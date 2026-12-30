using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

public sealed partial class SessionsViewModel
{
    /// <summary>Sin etiquetas seleccionadas se muestran todas; varias selecciones se combinan con O.</summary>
    public ObservableCollection<GraphGroupFilterItemViewModel> GraphTagFilters { get; } = [];
    public ObservableCollection<GraphClusterFilterItemViewModel> GraphClusters { get; } = [];
    public bool HasGraphTags => GraphTagFilters.Count > 0;
    public bool HasGraphClusters => GraphClusters.Count > 1;
    public bool IsGraphEmpty => LastGraph is not null && NodeCount == 0;
    public string GraphEmptyMessage => LocalizationService.Instance[
        IsGraphFiltered ? "Sessions_Graph_NoMatches" : "Sessions_Graph_NoNotes"];

    // Propiedad de instancia para bindings y cambio de idioma en caliente.
#pragma warning disable CA1822
    public string[] GraphExplorationOptions =>
    [
        LocalizationService.Instance["Sessions_Graph_AllNotes"],
        LocalizationService.Instance["Sessions_Graph_Orphans"],
        LocalizationService.Instance["Sessions_Graph_CrossSession"]
    ];
#pragma warning restore CA1822

    public string GraphDiscoverySummary => LocalizedTextFormatter.Resolve(LocalizedTextFormatter.Format("Sessions_Graph_DiscoverySummary",
        LastGraph?.Nodes.Count(n => n.ConnectionCount == 0) ?? 0,
        LastGraph?.Edges.Count(e => e.FromSessionId != e.ToSessionId) ?? 0,
        Math.Max(0, GraphClusters.Count - 1)));

    [ObservableProperty]
    private int _graphExplorationIndex;

    [ObservableProperty]
    private GraphClusterFilterItemViewModel? _selectedGraphCluster;

    [ObservableProperty]
    private string _graphSearchText = string.Empty;

    [ObservableProperty]
    private bool _showGraphMesh = true;

    [ObservableProperty]
    private bool _showGraphLabels = true;

    [ObservableProperty]
    private double _graphNodeSize = 1;

    [ObservableProperty]
    private double _graphLinkThickness = 1;

    /// <summary>Rotación automática de todas las esferas del grafo. Se inicializa en el constructor desde
    /// <see cref="AppSettings.SessionsGraphRotationEnabled"/>; solo el botón del visor la guarda.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GraphRotationTooltip))]
    private bool _isGraphRotationEnabled;

    public string GraphRotationTooltip => LocalizationService.Instance[IsGraphRotationEnabled
        ? "Sessions_Graph_RotationPause" : "Sessions_Graph_RotationResume"];

    public event Action? GraphDisplayChanged;
    public event Action<string>? GraphCameraRequested;
    public event Action? GraphRotationChanged;

    partial void OnIsGraphRotationEnabledChanged(bool value) => GraphRotationChanged?.Invoke();

    /// <summary>Elección explícita del usuario: se aplica a todas las esferas a la vez y se recuerda entre
    /// ejecuciones mediante <see cref="SettingsService"/>.</summary>
    [RelayCommand]
    private void ToggleGraphRotation()
    {
        IsGraphRotationEnabled = !IsGraphRotationEnabled;
        if (_settingsService is null) return;
        _settingsService.Settings.SessionsGraphRotationEnabled = IsGraphRotationEnabled;
        _settingsService.Save();
    }

    /// <summary>El sistema pide reducir el movimiento: sin una elección guardada, las esferas quedan quietas
    /// durante esta ejecución. No se persiste, para no convertir el valor del sistema en una preferencia propia.</summary>
    public void ApplySystemReducedMotion()
    {
        if (HasExplicitGraphRotationPreference) return;
        IsGraphRotationEnabled = false;
    }

    public bool HasExplicitGraphRotationPreference => _settingsService?.Settings.SessionsGraphRotationEnabled is not null;

    /// <summary>Panel izquierdo con la lista de sesiones y sus tarjetas enlazadas. Se inicializa en el
    /// constructor desde <see cref="AppSettings.SessionsListPanelVisible"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SessionsListPanelTooltip))]
    private bool _isSessionsListPanelVisible = true;

    /// <summary>Panel «Sesiones visibles» a la derecha del grafo. Es la preferencia del usuario: la vista lo
    /// oculta además mientras el lienzo es demasiado estrecho, y entonces sus filtros siguen en Filtrar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GraphSessionPanelTooltip))]
    private bool _isGraphSessionPanelVisible = true;

    public string SessionsListPanelTooltip => LocalizationService.Instance[IsSessionsListPanelVisible
        ? "Sessions_ListPanel_Hide" : "Sessions_ListPanel_Show"];

    public string GraphSessionPanelTooltip => LocalizationService.Instance[IsGraphSessionPanelVisible
        ? "Sessions_GraphPanel_Hide" : "Sessions_GraphPanel_Show"];

    [RelayCommand]
    private void ToggleSessionsListPanel()
    {
        IsSessionsListPanelVisible = !IsSessionsListPanelVisible;
        if (_settingsService is null) return;
        _settingsService.Settings.SessionsListPanelVisible = IsSessionsListPanelVisible;
        _settingsService.Save();
    }

    [RelayCommand]
    private void ToggleGraphSessionPanel()
    {
        IsGraphSessionPanelVisible = !IsGraphSessionPanelVisible;
        if (_settingsService is null) return;
        _settingsService.Settings.SessionsGraphPanelVisible = IsGraphSessionPanelVisible;
        _settingsService.Save();
    }

    /// <summary>Clic sobre una esfera: selecciona su sesión en la lista, como un clic en su fila. El grupo de
    /// notas de la raíz del vault no tiene fila y no cambia la selección.</summary>
    public void SelectGraphSession(string sessionId)
    {
        if (Sessions.FirstOrDefault(s => s.Session.Id == sessionId) is { } item) SelectedSession = item;
    }

    partial void OnGraphSearchTextChanged(string value) => OnGraphFilterToggled();
    partial void OnShowGraphMeshChanged(bool value) => OnGraphDisplayChanged();
    partial void OnShowGraphLabelsChanged(bool value) => OnGraphDisplayChanged();
    partial void OnGraphNodeSizeChanged(double value) => OnGraphDisplayChanged();
    partial void OnGraphLinkThicknessChanged(double value) => OnGraphDisplayChanged();

    private void OnGraphDisplayChanged()
    {
        GraphDisplayChanged?.Invoke();
        SaveGraphViewState();
    }

    // Estado restaurado de ajustes; se aplica al reconstruir los filtros con el primer grafo cargado.
    private HashSet<string> _persistedHiddenGroups = new(StringComparer.Ordinal);
    private HashSet<string> _persistedTags = new(StringComparer.OrdinalIgnoreCase);
    private string _persistedClusterId = string.Empty;
    private bool _graphFiltersRestored;

    /// <summary>Carga en los campos de respaldo (sin guardar de vuelta) lo guardado en ajustes.</summary>
    private void RestoreGraphViewState()
    {
        if (_settingsService?.Settings is not { } s) return;
        _restoringGraphViewState = true;
        try { RestoreGraphViewStateCore(s); }
        finally { _restoringGraphViewState = false; }
    }

    private bool _restoringGraphViewState;

    private void RestoreGraphViewStateCore(AppSettings s)
    {
        GraphSearchText = s.SessionsGraphSearchText ?? string.Empty;
        GraphExplorationIndex = Math.Clamp(s.SessionsGraphExplorationIndex, 0, 2);
        ShowGraphMesh = s.SessionsGraphShowMesh;
        ShowGraphLabels = s.SessionsGraphShowLabels;
        GraphNodeSize = ValidScale(s.SessionsGraphNodeSize);
        GraphLinkThickness = ValidScale(s.SessionsGraphLinkThickness);
        _persistedHiddenGroups = new HashSet<string>(s.SessionsGraphHiddenGroups ?? [], StringComparer.Ordinal);
        _persistedTags = new HashSet<string>(s.SessionsGraphSelectedTags ?? [], StringComparer.OrdinalIgnoreCase);
        _persistedClusterId = s.SessionsGraphClusterId ?? string.Empty;
    }

    private static double ValidScale(double value) => double.IsFinite(value) && value > 0 ? value : 1;

    private void SaveGraphViewState()
    {
        if (_settingsService is null || _restoringGraphViewState) return;
        var s = _settingsService.Settings;
        s.SessionsGraphSearchText = GraphSearchText;
        s.SessionsGraphExplorationIndex = GraphExplorationIndex;
        s.SessionsGraphShowMesh = ShowGraphMesh;
        s.SessionsGraphShowLabels = ShowGraphLabels;
        s.SessionsGraphNodeSize = GraphNodeSize;
        s.SessionsGraphLinkThickness = GraphLinkThickness;
        // Sin grafo cargado aún no se conocen los grupos, etiquetas ni clusters: se conserva lo guardado.
        if (LastGraph is not null)
        {
            s.SessionsGraphHiddenGroups = GraphGroupFilters.Where(f => !f.IsActive).Select(f => f.GroupId).ToList();
            s.SessionsGraphSelectedTags = GraphTagFilters.Where(f => f.IsActive).Select(f => f.GroupId).ToList();
            s.SessionsGraphClusterId = SelectedGraphCluster?.Id ?? string.Empty;
        }
        try { _settingsService.Save(); }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { }
    }

    [RelayCommand]
    private void FitGraph() => GraphCameraRequested?.Invoke("fit");

    [RelayCommand]
    private void ZoomInGraph() => GraphCameraRequested?.Invoke("in");

    [RelayCommand]
    private void ZoomOutGraph() => GraphCameraRequested?.Invoke("out");

    [RelayCommand]
    private void IsolateGraphSession(GraphGroupFilterItemViewModel item)
    {
        if (!GraphGroupFilters.Contains(item)) return;
        _updatingGraphFilters = true;
        try
        {
            foreach (var group in GraphGroupFilters) group.IsActive = group == item;
        }
        finally { _updatingGraphFilters = false; }
        OnGraphFilterToggled();
        FitGraph();
    }

    private bool _updatingGraphFilters;

    partial void OnGraphExplorationIndexChanged(int value) => OnGraphFilterToggled();
    partial void OnSelectedGraphClusterChanged(GraphClusterFilterItemViewModel? value) => OnGraphFilterToggled();

    /// <summary>Conserva filtros que siguen existiendo y elimina selecciones obsoletas tras editar notas.
    /// Las opciones siempre proceden del vault completo, nunca del subconjunto visible.</summary>
    private void RebuildGraphDiscoveryFilters(SessionGraph graph)
    {
        _updatingGraphFilters = true;
        try
        {
            var selectedTags = GraphTagFilters.Where(f => f.IsActive).Select(f => f.GroupId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var selectedClusterId = SelectedGraphCluster?.Id;
            if (!_graphFiltersRestored)
            {
                selectedTags.UnionWith(_persistedTags);
                if (!string.IsNullOrEmpty(_persistedClusterId)) selectedClusterId = _persistedClusterId;
                _graphFiltersRestored = true;
            }
            GraphTagFilters.Clear();
            foreach (var tag in graph.Nodes.SelectMany(n => n.Tags).Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase))
                GraphTagFilters.Add(new GraphGroupFilterItemViewModel(tag, tag,
                    selectedTags.Contains(tag), OnGraphFilterToggled));

            GraphClusters.Clear();
            GraphClusters.Add(new GraphClusterFilterItemViewModel(string.Empty,
                LocalizationService.Instance["Sessions_Graph_AllClusters"]));
            foreach (var group in graph.Nodes.Where(n => n.ClusterSize > 1).GroupBy(n => n.ClusterId)
                         .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            {
                var representative = group.OrderByDescending(n => n.ConnectionCount)
                    .ThenBy(n => n.Title, StringComparer.CurrentCultureIgnoreCase).First();
                var label = representative.Title + " · " + representative.SessionName + " · " +
                    Plural.Get("Sessions_Graph_Summary_Notes", group.Count(), group.Count());
                GraphClusters.Add(new GraphClusterFilterItemViewModel(group.Key, label));
            }
            SelectedGraphCluster = GraphClusters.FirstOrDefault(c => c.Id == selectedClusterId) ?? GraphClusters[0];
        }
        finally
        {
            _updatingGraphFilters = false;
        }
        OnPropertyChanged(nameof(HasGraphTags));
        OnPropertyChanged(nameof(HasGraphClusters));
        OnPropertyChanged(nameof(GraphDiscoverySummary));
    }

    private SessionGraph FilterGraph(SessionGraph graph)
    {
        var groups = GraphGroupFilters.Where(f => f.IsActive).Select(f => f.GroupId).ToHashSet();
        var tags = GraphTagFilters.Where(f => f.IsActive).Select(f => f.GroupId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var clusterId = SelectedGraphCluster?.Id;
        var terms = GraphSearchText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var nodes = graph.Nodes.Where(n => groups.Contains(n.SessionId)
            && terms.All(term => n.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || n.RelativePath.Contains(term, StringComparison.OrdinalIgnoreCase)
                || n.SessionName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || n.Tags.Any(tag => tag.Contains(term.TrimStart('#'), StringComparison.OrdinalIgnoreCase)))
            && (tags.Count == 0 || n.Tags.Any(tags.Contains))
            && (string.IsNullOrEmpty(clusterId) || n.ClusterId == clusterId)
            && (GraphExplorationIndex != 1 || n.ConnectionCount == 0)
            && (GraphExplorationIndex != 2 || n.HasCrossSessionLinks)).ToList();
        var ids = nodes.Select(n => n.GlobalId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var edges = graph.Edges.Where(e => ids.Contains(e.FromGlobalId) && ids.Contains(e.ToGlobalId)
            && (GraphExplorationIndex != 2 || e.FromSessionId != e.ToSessionId)).ToList();
        if (GraphExplorationIndex == 2)
        {
            var endpoints = edges.SelectMany(e => new[] { e.FromGlobalId, e.ToGlobalId })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            nodes.RemoveAll(n => !endpoints.Contains(n.GlobalId));
        }
        return new SessionGraph { Nodes = nodes, Edges = edges };
    }

    [RelayCommand]
    private void ResetGraphFilters()
    {
        _updatingGraphFilters = true;
        try
        {
            foreach (var group in GraphGroupFilters) group.IsActive = true;
            foreach (var tag in GraphTagFilters) tag.IsActive = false;
            GraphSearchText = string.Empty;
            GraphExplorationIndex = 0;
            SelectedGraphCluster = GraphClusters.FirstOrDefault();
        }
        finally
        {
            _updatingGraphFilters = false;
        }
        OnGraphFilterToggled();
    }
}

/// <summary>Opción de navegación derivada de una componente conexa; no almacena ni duplica notas.</summary>
public sealed record GraphClusterFilterItemViewModel(string Id, string Label);
