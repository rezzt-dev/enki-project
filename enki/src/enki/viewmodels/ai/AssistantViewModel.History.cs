using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Organización de la barra de conversaciones: fijar chats arriba, agrupar por ámbito o por fecha y
/// filtrar por agente. Ninguna de estas opciones cambia el ámbito ni el contenido de un chat; solo cómo se lista.</summary>
public sealed partial class AssistantViewModel
{
    private const string FilterAll = "all";
    private const string FilterPinned = "pinned";
    private const string FilterAgentPrefix = "agent:";

    /// <summary>Filtros de la barra: todas, fijadas y uno por cada agente con chats en este vault.</summary>
    public ObservableCollection<AiHistoryFilterViewModel> HistoryFilters { get; } = [];

    public bool HasHistoryFilters => HistoryFilters.Count > 1;

    private string _historyFilterKey = FilterAll;

    [ObservableProperty]
    private bool _historyGroupByDate;

    partial void OnHistoryGroupByDateChanged(bool value)
    {
        if (_settingsService.Settings.Ai.HistoryGroupByDate != value)
        {
            _settingsService.Settings.Ai.HistoryGroupByDate = value;
            TrySaveSettings();
        }
        OnPropertyChanged(nameof(HistoryGroupingTooltip));
        RebuildSessionList();
    }

    public string HistoryGroupingTooltip => LocalizationService.Instance[HistoryGroupByDate
        ? "Assistant_History_GroupByScope"
        : "Assistant_History_GroupByDate"];

    /// <summary>Conversaciones del vault abierto (sin contar las antiguas sin asignar), para la cabecera.</summary>
    public string HistoryCountLabel => _chats.Sessions.Count(BelongsToVault).ToString(LocalizationService.Instance.CurrentCulture);

    public bool CanCreateAgentFromChat => !IsDraft;

    [RelayCommand]
    private void ToggleHistoryGrouping() => HistoryGroupByDate = !HistoryGroupByDate;

    [RelayCommand]
    private void SelectHistoryFilter(AiHistoryFilterViewModel? filter)
    {
        if (filter is null || filter.Key == _historyFilterKey) return;
        _historyFilterKey = filter.Key;
        RebuildSessionList();
    }

    [RelayCommand]
    private void TogglePinSession(AiChatSessionItemViewModel? item)
    {
        if (item is null) return;
        item.Session.IsPinned = !item.Session.IsPinned;
        if (!TrySaveSession(item.Session, touch: false)) item.Session.IsPinned = !item.Session.IsPinned;
        RebuildSessionList();
    }

    /// <summary>Renombrar desde el menú de una fila: abre la conversación y pone su título en edición.</summary>
    [RelayCommand]
    private void RenameSession(AiChatSessionItemViewModel? item)
    {
        if (item is null) return;
        if (item.Session != _activeSession) SelectSession(item);
        if (item.Session == _activeSession) BeginRename();
    }

    private bool MatchesHistoryFilter(AiChatSession session) => _historyFilterKey switch
    {
        FilterAll => true,
        FilterPinned => session.IsPinned,
        var key when key.StartsWith(FilterAgentPrefix, StringComparison.Ordinal) =>
            AgentFilterKey(session) == key,
        _ => true
    };

    private static string? AgentFilterKey(AiChatSession session) =>
        session.AgentId is { } id ? FilterAgentPrefix + id : null;

    /// <summary>Rehace los filtros con lo que hay en el vault; un filtro que se queda sin chats vuelve a «todas».</summary>
    private void RebuildHistoryFilters(List<AiChatSession> vaultSessions)
    {
        var filters = new List<AiHistoryFilterViewModel>
        {
            new(FilterAll, LocalizationService.Instance["Assistant_History_Filter_All"], MaterialIconKind.ForumOutline, vaultSessions.Count),
            new(FilterPinned, LocalizationService.Instance["Assistant_History_Filter_Pinned"], MaterialIconKind.PinOutline,
                vaultSessions.Count(s => s.IsPinned))
        };
        foreach (var group in vaultSessions.Where(s => s.AgentId is not null).GroupBy(s => s.AgentId!))
        {
            var latest = group.OrderByDescending(s => s.UpdatedUtc).First();
            var agent = _chats.Agents.Find(group.Key);
            filters.Add(new AiHistoryFilterViewModel(FilterAgentPrefix + group.Key,
                agent?.Name ?? latest.AgentName ?? LocalizationService.Instance["Assistant_Agents_Deleted"],
                AiAgentIcons.Parse(agent?.Icon ?? latest.AgentIcon), group.Count()));
        }
        if (filters.All(f => f.Key != _historyFilterKey)
            || (_historyFilterKey == FilterPinned && filters[1].Count == 0)) _historyFilterKey = FilterAll;

        HistoryFilters.Clear();
        foreach (var filter in filters)
        {
            // «Fijadas» solo aparece cuando hay alguna.
            if (filter.Key == FilterPinned && filter.Count == 0) continue;
            filter.IsActive = filter.Key == _historyFilterKey;
            HistoryFilters.Add(filter);
        }
        OnPropertyChanged(nameof(HasHistoryFilters));
        OnPropertyChanged(nameof(HistoryCountLabel));
    }

    /// <summary>Grupos de la barra: fijadas arriba y el resto por ámbito (vault y cada sesión) o por fecha.</summary>
    private IEnumerable<AiChatGroupViewModel> BuildHistoryGroups(IReadOnlyList<AiChatSessionItemViewModel> items)
    {
        var pinned = items.Where(item => item.Session.IsPinned).ToList();
        if (pinned.Count > 0 && _historyFilterKey != FilterPinned)
            yield return new AiChatGroupViewModel(LocalizationService.Instance["Assistant_History_Pinned"], pinned,
                Icon: MaterialIconKind.PinOutline);
        var rest = _historyFilterKey == FilterPinned ? items : items.Where(item => !item.Session.IsPinned).ToList();

        if (HistoryGroupByDate)
        {
            foreach (var group in rest.GroupBy(item => DateBucket(item.Session.UpdatedUtc)).OrderBy(group => group.Key.Order))
                yield return new AiChatGroupViewModel(group.Key.Label, group.ToList());
            yield break;
        }

        foreach (var group in rest.GroupBy(item => item.Session.SessionId).OrderBy(group => group.Key is null ? 0 : 1))
        {
            var title = group.Key is null
                ? LocalizationService.Instance["Assistant_Scope_Vault"]
                : ScopeNameFor(group.Key, group.First().Session.SessionName);
            yield return new AiChatGroupViewModel(title, group.ToList(),
                Icon: group.Key is null ? MaterialIconKind.ArchiveOutline : MaterialIconKind.FolderOutline);
        }
    }

    /// <summary>Tramo de fecha de una conversación, en la hora local: hoy, ayer, últimos 7 días, últimos 30 días y,
    /// después, por mes.</summary>
    private static (int Order, string Label) DateBucket(DateTime updatedUtc)
    {
        var culture = LocalizationService.Instance.CurrentCulture;
        var day = updatedUtc.ToLocalTime().Date;
        var today = DateTime.Today;
        var days = (today - day).Days;
        if (days <= 0) return (0, LocalizationService.Instance["Assistant_History_Today"]);
        if (days == 1) return (1, LocalizationService.Instance["Assistant_History_Yesterday"]);
        if (days < 7) return (2, LocalizationService.Instance["Assistant_History_Last7Days"]);
        if (days < 30) return (3, LocalizationService.Instance["Assistant_History_Last30Days"]);
        // Meses más antiguos: el orden es la distancia en meses, para que el más reciente vaya antes.
        var months = (today.Year - day.Year) * 12 + today.Month - day.Month;
        return (4 + months, day.ToString("MMMM yyyy", culture));
    }
}

/// <summary>Filtro de la barra de conversaciones.</summary>
public sealed partial class AiHistoryFilterViewModel(string key, string label, MaterialIconKind icon, int count) : ObservableObject
{
    public string Key { get; } = key;
    public string Label { get; } = label;
    public MaterialIconKind Icon { get; } = icon;
    public int Count { get; } = count;
    public string CountLabel => Count.ToString(LocalizationService.Instance.CurrentCulture);

    [ObservableProperty]
    private bool _isActive;
}
