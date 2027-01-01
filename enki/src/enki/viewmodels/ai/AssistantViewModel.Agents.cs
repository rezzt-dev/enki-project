using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Agentes del asistente (<see cref="AiAgent"/>): especificaciones reutilizables para tareas concretas que
/// el usuario crea, edita, fija y elige antes de empezar un chat. Elegir un agente fija su especificación en el
/// prompt de sistema de la conversación (se copia al chat, como una skill) y aplica sus valores por defecto de
/// modelo, capacidad y web al chat que se va a empezar; la bienvenida enseña entonces sus frases de inicio. Ver
/// <c>.docs/project-info/asistente-ia.md</c>, sección «agentes».</summary>
public sealed partial class AssistantViewModel : IEditorDraft
{
    private AiAgentService AgentLibrary => _chats.Agents;

    /// <summary>Biblioteca de agentes, con los fijados primero.</summary>
    public ObservableCollection<AiAgentItemViewModel> AgentItems { get; } = [];

    /// <summary>Hasta seis agentes para la galería de la bienvenida.</summary>
    public ObservableCollection<AiAgentItemViewModel> FeaturedAgents { get; } = [];

    public bool HasAgents => AgentItems.Count > 0;

    public bool HasNoAgents => AgentItems.Count == 0;

    // ===================== Agente del chat =====================

    /// <summary>Agente elegido para el chat que aún no se ha empezado. En uno empezado el agente ya es fijo y se
    /// lee del propio chat.</summary>
    [ObservableProperty]
    private AiAgent? _draftAgent;

    partial void OnDraftAgentChanged(AiAgent? value)
    {
        RefreshAgentState();
        if (!_restoringDraft) ScheduleDraftSave();
    }

    /// <summary>El agente fija el prompt de sistema de la conversación, así que se elige antes del primer mensaje.</summary>
    public bool CanPickAgent => CanPickSkill;

    public string? ActiveAgentName => _activeSession is not null ? _activeSession.AgentName : DraftAgent?.Name;

    public bool HasActiveAgent => !string.IsNullOrWhiteSpace(ActiveAgentName);

    public MaterialIconKind ActiveAgentIcon =>
        AiAgentIcons.Parse(_activeSession is not null ? _activeSession.AgentIcon : DraftAgent?.Icon);

    /// <summary>El agente vivo de la biblioteca que corresponde al chat: el elegido o, en un chat empezado, el que
    /// lo originó si todavía existe.</summary>
    private AiAgent? LibraryAgent => _activeSession is not null ? AgentLibrary.Find(_activeSession.AgentId) : DraftAgent;

    public string ActiveAgentDescription => LibraryAgent?.Description is { Length: > 0 } description
        ? description
        : LocalizationService.Instance["Assistant_Agents_NoDescription"];

    /// <summary>Frases de inicio del agente para la bienvenida.</summary>
    public ObservableCollection<string> ActiveAgentStarters { get; } = [];

    public bool HasActiveAgentStarters => ActiveAgentStarters.Count > 0;

    /// <summary>Saludo de la bienvenida según la hora local. De instancia porque la vista lo enlaza y se vuelve a
    /// leer en cada refresco del chat.</summary>
#pragma warning disable CA1822
    public string WelcomeGreeting => LocalizationService.Instance[DateTime.Now.Hour switch
    {
        >= 6 and < 13 => "Assistant_Welcome_GreetingMorning",
        >= 13 and < 21 => "Assistant_Welcome_GreetingAfternoon",
        _ => "Assistant_Welcome_GreetingEvening"
    }];
#pragma warning restore CA1822

    /// <summary>La bienvenida sin agente enseña las sugerencias genéricas y la galería.</summary>
    public bool ShowGenericWelcome => !HasActiveAgent;

    /// <summary>Texto del botón de la cabecera: el agente del chat o «Sin agente».</summary>
    public string AgentButtonLabel => ActiveAgentName ?? LocalizationService.Instance["Assistant_Agents_None"];

    public string AgentButtonTooltip => CanPickAgent
        ? LocalizationService.Instance["Assistant_Agents_Pick_Tooltip"]
        : HasActiveAgent
            ? string.Format(LocalizationService.Instance.CurrentCulture,
                LocalizationService.Instance["Assistant_Agents_Fixed_Tooltip"], ActiveAgentName)
            : LocalizationService.Instance["Assistant_Agents_Locked_Tooltip"];

    /// <summary>Cambia cuando cambia el agente elegido, para que la bienvenida vuelva a entrar con su animación.</summary>
    [ObservableProperty]
    private int _welcomeRevision;

    [ObservableProperty]
    private bool _isAgentPickerOpen;

    [RelayCommand]
    private void ToggleAgentPicker()
    {
        if (!IsAgentPickerOpen) RebuildAgentList();
        IsAgentPickerOpen = !IsAgentPickerOpen;
    }

    /// <summary>Elige el agente del chat que se va a empezar y aplica sus valores por defecto.</summary>
    [RelayCommand]
    private void PickAgent(AiAgentItemViewModel? item)
    {
        IsAgentPickerOpen = false;
        if (item is null) return;
        if (!CanPickAgent)
        {
            StartChatWithAgent(item);
            return;
        }
        SelectDraftAgent(item.Agent);
        ComposerFocusRequested?.Invoke();
    }

    /// <summary>Galería, barra lateral y «usar» del editor: empieza un chat nuevo con el agente.</summary>
    [RelayCommand]
    private void StartChatWithAgent(AiAgentItemViewModel? item)
    {
        if (item is null) return;
        if (IsSending)
        {
            SwitchChat(null).StartChatWithAgent(item);
            return;
        }
        if (!IsDraft || HasMessages)
        {
            SaveDraft();
            StartNewChat();
            RestoreDraft();
        }
        IsPanelHistoryOpen = false;
        SelectDraftAgent(item.Agent);
        ComposerFocusRequested?.Invoke();
    }

    [RelayCommand]
    private void ClearAgent()
    {
        IsAgentPickerOpen = false;
        if (!CanPickAgent) return;
        DraftAgent = null;
    }

    /// <summary>Una frase de inicio del agente rellena el compositor; no envía sola.</summary>
    [RelayCommand]
    private void UseAgentStarter(string? starter)
    {
        if (string.IsNullOrWhiteSpace(starter)) return;
        DraftText = starter;
        ComposerFocusRequested?.Invoke();
    }

    private void SelectDraftAgent(AiAgent agent)
    {
        DraftAgent = agent.Clone();
        if (agent.Model.Length > 0 && ModelOptions.Any(m => string.Equals(m.Alias, agent.Model, StringComparison.OrdinalIgnoreCase)))
            SelectedModel = FindModel(agent.Model);
        if (agent.Effort is { } effort) RestoreEffort(effort);
        if (agent.WebAccess is { } web)
        {
            _draftWebAccess = web;
            RefreshWebAccessState();
        }
    }

    private void RefreshAgentState()
    {
        ActiveAgentStarters.Clear();
        foreach (var starter in LibraryAgent?.Starters ?? []) ActiveAgentStarters.Add(starter);
        foreach (var item in AgentItems) item.IsSelected = _activeSession is null && item.Id == DraftAgent?.Id;
        OnPropertyChanged(nameof(CanPickAgent));
        OnPropertyChanged(nameof(ActiveAgentName));
        OnPropertyChanged(nameof(HasActiveAgent));
        OnPropertyChanged(nameof(ActiveAgentIcon));
        OnPropertyChanged(nameof(ActiveAgentDescription));
        OnPropertyChanged(nameof(HasActiveAgentStarters));
        OnPropertyChanged(nameof(ShowGenericWelcome));
        OnPropertyChanged(nameof(AgentButtonLabel));
        OnPropertyChanged(nameof(AgentButtonTooltip));
        OnPropertyChanged(nameof(WelcomeTitle));
        OnPropertyChanged(nameof(WelcomeGreeting));
        // La bienvenida solo vuelve a entrar si cambia de verdad quién recibe al usuario, no en cada refresco.
        var welcomeKey = (_activeSession?.Id ?? string.Empty) + "|" + (_activeSession?.AgentId ?? DraftAgent?.Id);
        if (welcomeKey == _welcomeAgentKey) return;
        _welcomeAgentKey = welcomeKey;
        WelcomeRevision++;
    }

    private string? _welcomeAgentKey;

    /// <summary>Rehace la biblioteca visible: tras cualquier cambio de agentes o del historial (el número de chats
    /// de cada agente depende del vault abierto).</summary>
    private void RebuildAgentList()
    {
        var counts = _chats.Sessions.Where(BelongsToVault).Where(s => s.AgentId is not null)
            .GroupBy(s => s.AgentId!).ToDictionary(g => g.Key, g => g.Count());
        AgentItems.Clear();
        FeaturedAgents.Clear();
        foreach (var agent in AgentLibrary.Agents)
        {
            var item = new AiAgentItemViewModel(agent, counts.GetValueOrDefault(agent.Id))
            {
                IsSelected = _activeSession is null && agent.Id == DraftAgent?.Id
            };
            AgentItems.Add(item);
            if (FeaturedAgents.Count < 6) FeaturedAgents.Add(item);
        }
        // Un agente borrado deja de estar elegido en el chat que aún no se ha empezado.
        if (DraftAgent is { } draft && AgentLibrary.Find(draft.Id) is null) DraftAgent = null;
        OnPropertyChanged(nameof(HasAgents));
        OnPropertyChanged(nameof(HasNoAgents));
        RefreshAgentState();
    }

    // ===================== Barra de conversaciones =====================

    [ObservableProperty]
    private bool _isAgentShelfCollapsed;

    partial void OnIsAgentShelfCollapsedChanged(bool value)
    {
        if (_settingsService.Settings.Ai.AgentShelfCollapsed == value) return;
        _settingsService.Settings.Ai.AgentShelfCollapsed = value;
        TrySaveSettings();
    }

    [RelayCommand]
    private void ToggleAgentShelf() => IsAgentShelfCollapsed = !IsAgentShelfCollapsed;

    [RelayCommand]
    private void ToggleAgentPin(AiAgentItemViewModel? item)
    {
        if (item is null) return;
        TryChangeAgents(() => AgentLibrary.SetPinned(item.Id, !item.IsPinned));
    }

    [RelayCommand]
    private void DuplicateAgent(AiAgentItemViewModel? item)
    {
        if (item is null) return;
        var name = string.Format(LocalizationService.Instance.CurrentCulture,
            LocalizationService.Instance["Assistant_Agents_CopyName"], item.Name);
        TryChangeAgents(() => AgentLibrary.Duplicate(item.Id, name));
    }

    // ===================== Borrar =====================

    [ObservableProperty]
    private AiAgentItemViewModel? _pendingDeleteAgent;

    [RelayCommand]
    private void RequestDeleteAgent(AiAgentItemViewModel? item)
    {
        IsAgentPickerOpen = false;
        PendingDeleteAgent = item;
    }

    [RelayCommand]
    private void CancelDeleteAgent() => PendingDeleteAgent = null;

    [RelayCommand]
    private void ConfirmDeleteAgent()
    {
        if (PendingDeleteAgent is not { } item) return;
        PendingDeleteAgent = null;
        if (TryChangeAgents(() => AgentLibrary.Delete(item.Id)) && IsAgentEditorOpen && _editingAgentId == item.Id)
            IsAgentEditorOpen = false;
    }

    // ===================== Editor =====================

    /// <summary>Agente que se está editando; <see langword="null"/> al crear uno nuevo.</summary>
    private string? _editingAgentId;

    [ObservableProperty]
    private bool _isAgentEditorOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSaveAgent), nameof(AgentNameCounter))]
    [NotifyCanExecuteChangedFor(nameof(SaveAgentCommand), nameof(SaveAndUseAgentCommand))]
    private string _agentEditorName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AgentDescriptionCounter))]
    private string _agentEditorDescription = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSaveAgent), nameof(AgentInstructionsCounter))]
    [NotifyCanExecuteChangedFor(nameof(SaveAgentCommand), nameof(SaveAndUseAgentCommand))]
    private string _agentEditorInstructions = string.Empty;

    [ObservableProperty]
    private string _agentEditorStarter1 = string.Empty;

    [ObservableProperty]
    private string _agentEditorStarter2 = string.Empty;

    [ObservableProperty]
    private string _agentEditorStarter3 = string.Empty;

    [ObservableProperty]
    private string _agentEditorStarter4 = string.Empty;

    [ObservableProperty]
    private AiAgentChoice? _agentEditorModel;

    [ObservableProperty]
    private AiAgentChoice? _agentEditorEffort;

    [ObservableProperty]
    private AiAgentChoice? _agentEditorWeb;

    [ObservableProperty]
    private string? _agentEditorError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AgentEditorIconKind))]
    private string _agentEditorIcon = AiAgent.DefaultIcon;

    public MaterialIconKind AgentEditorIconKind => AiAgentIcons.Parse(AgentEditorIcon);

    public bool IsEditingExistingAgent => _editingAgentId is not null;

    public string AgentEditorTitle => LocalizationService.Instance[IsEditingExistingAgent
        ? "Assistant_AgentEditor_EditTitle"
        : "Assistant_AgentEditor_NewTitle"];

    public bool CanSaveAgent => AgentEditorName.Trim().Length > 0 && AgentEditorInstructions.Trim().Length > 0;

    public string AgentNameCounter => Counter(AgentEditorName, AiAgent.MaxNameLength);
    public string AgentDescriptionCounter => Counter(AgentEditorDescription, AiAgent.MaxDescriptionLength);
    public string AgentInstructionsCounter => Counter(AgentEditorInstructions, AiAgent.MaxInstructionsLength);

    public ObservableCollection<AiAgentIconOption> AgentIconOptions { get; } =
        new(AiAgent.IconCatalog.Select(name => new AiAgentIconOption(name)));

    /// <summary>Plantillas del editor. Se vuelven a crear al abrirlo para que sus textos sigan al idioma activo.</summary>
    public ObservableCollection<AiAgentTemplate> AgentTemplates { get; } = [];

    public ObservableCollection<AiAgentChoice> AgentModelChoices { get; } = [];
    public ObservableCollection<AiAgentChoice> AgentEffortChoices { get; } = [];
    public ObservableCollection<AiAgentChoice> AgentWebChoices { get; } = [];

    [RelayCommand]
    private void NewAgent() => OpenAgentEditor(null);

    [RelayCommand]
    private void EditAgent(AiAgentItemViewModel? item)
    {
        if (item is not null) OpenAgentEditor(AgentLibrary.Find(item.Id));
    }

    /// <summary>«Crear agente a partir de este chat»: parte de la skill y del contexto del chat abierto, que son lo
    /// más parecido a una especificación que ya ha escrito el usuario.</summary>
    [RelayCommand]
    private void NewAgentFromChat()
    {
        OpenAgentEditor(null);
        if (_activeSession is not { } session) return;
        AgentEditorName = AiAgent.SingleLine(session.Title, AiAgent.MaxNameLength);
        var parts = new[] { session.AgentInstructions, session.SkillInstructions, session.Context }
            .Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part!.Trim());
        AgentEditorInstructions = string.Join("\n\n", parts);
        AgentEditorStarter1 = session.Messages.FirstOrDefault(m => m.Role == AiChatRole.User)?.Text is { } first
            ? AiAgent.SingleLine(first, AiAgent.MaxStarterLength)
            : string.Empty;
    }

    [RelayCommand]
    private void ApplyAgentTemplate(AiAgentTemplate? template)
    {
        if (template is null) return;
        AgentEditorName = template.Name;
        AgentEditorDescription = template.Description;
        AgentEditorInstructions = template.Instructions;
        var starters = template.Starters.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        AgentEditorStarter1 = starters.ElementAtOrDefault(0) ?? string.Empty;
        AgentEditorStarter2 = starters.ElementAtOrDefault(1) ?? string.Empty;
        AgentEditorStarter3 = starters.ElementAtOrDefault(2) ?? string.Empty;
        AgentEditorStarter4 = starters.ElementAtOrDefault(3) ?? string.Empty;
        SelectAgentIcon(template.Icon);
    }

    [RelayCommand]
    private void PickAgentIcon(AiAgentIconOption? option)
    {
        if (option is not null) SelectAgentIcon(option.Name);
    }

    [RelayCommand]
    private void CancelAgentEditor() => IsAgentEditorOpen = false;

    [RelayCommand(CanExecute = nameof(CanSaveAgent))]
    private void SaveAgent() => SaveAgentCore();

    /// <summary>Guarda y empieza un chat nuevo con el agente.</summary>
    [RelayCommand(CanExecute = nameof(CanSaveAgent))]
    private void SaveAndUseAgent()
    {
        if (SaveAgentCore() is not { } saved) return;
        StartChatWithAgent(new AiAgentItemViewModel(saved, 0));
    }

    [RelayCommand]
    private void DeleteEditingAgent()
    {
        if (_editingAgentId is { } id && AgentItems.FirstOrDefault(a => a.Id == id) is { } item) RequestDeleteAgent(item);
    }

    private AiAgent? SaveAgentCore()
    {
        if (!CanSaveAgent) return null;
        AgentEditorError = null;
        var existing = _editingAgentId is { } id ? AgentLibrary.Find(id) : null;
        var agent = existing?.Clone() ?? new AiAgent();
        agent.Name = AgentEditorName;
        agent.Description = AgentEditorDescription;
        agent.Icon = AgentEditorIcon;
        agent.Instructions = AgentEditorInstructions;
        agent.Starters = [AgentEditorStarter1, AgentEditorStarter2, AgentEditorStarter3, AgentEditorStarter4];
        agent.Model = AgentEditorModel?.Value ?? string.Empty;
        agent.Effort = AgentEditorEffort?.Value is { Length: > 0 } effort ? effort : null;
        agent.WebAccess = AgentEditorWeb?.Value switch { "on" => true, "off" => false, _ => null };

        AiAgent? saved = null;
        if (!TryChangeAgents(() => saved = AgentLibrary.Save(agent), reportInEditor: true)) return null;
        IsAgentEditorOpen = false;
        // Editar el agente elegido para el chat que aún no se ha empezado lo actualiza también ahí.
        if (saved is not null && _activeSession is null && DraftAgent?.Id == saved.Id) DraftAgent = saved.Clone();
        return saved;
    }

    private void OpenAgentEditor(AiAgent? agent)
    {
        IsAgentPickerOpen = false;
        _editingAgentId = agent?.Id;
        AgentEditorError = null;
        BuildAgentChoices();
        AgentTemplates.Clear();
        foreach (var template in AiAgentTemplate.All) AgentTemplates.Add(template with { });
        AgentEditorName = agent?.Name ?? string.Empty;
        AgentEditorDescription = agent?.Description ?? string.Empty;
        AgentEditorInstructions = agent?.Instructions ?? string.Empty;
        var starters = agent?.Starters ?? [];
        AgentEditorStarter1 = starters.ElementAtOrDefault(0) ?? string.Empty;
        AgentEditorStarter2 = starters.ElementAtOrDefault(1) ?? string.Empty;
        AgentEditorStarter3 = starters.ElementAtOrDefault(2) ?? string.Empty;
        AgentEditorStarter4 = starters.ElementAtOrDefault(3) ?? string.Empty;
        AgentEditorModel = AgentModelChoices.FirstOrDefault(c => string.Equals(c.Value, agent?.Model ?? string.Empty,
            StringComparison.OrdinalIgnoreCase)) ?? AgentModelChoices.FirstOrDefault();
        AgentEditorEffort = AgentEffortChoices.FirstOrDefault(c => c.Value == (agent?.Effort ?? string.Empty)) ?? AgentEffortChoices[0];
        var web = agent?.WebAccess switch { true => "on", false => "off", _ => string.Empty };
        AgentEditorWeb = AgentWebChoices.FirstOrDefault(c => c.Value == web) ?? AgentWebChoices[0];
        SelectAgentIcon(agent?.Icon ?? AiAgent.DefaultIcon);
        OnPropertyChanged(nameof(IsEditingExistingAgent));
        OnPropertyChanged(nameof(AgentEditorTitle));
        _agentEditorPristine = AgentEditorSnapshot();
        IsAgentEditorOpen = true;
    }

    private string _agentEditorPristine = string.Empty;

    // El editor de agentes no tiene viewmodel propio: el borrador es este.
    bool IEditorDraft.HasUnsavedChanges => AgentEditorSnapshot() != _agentEditorPristine;

    private string AgentEditorSnapshot() => EditorSnapshot.Of(AgentEditorName, AgentEditorDescription,
        AgentEditorInstructions, AgentEditorStarter1, AgentEditorStarter2, AgentEditorStarter3, AgentEditorStarter4,
        AgentEditorModel?.Value, AgentEditorEffort?.Value, AgentEditorWeb?.Value, AgentEditorIcon);

    private void BuildAgentChoices()
    {
        var inherit = LocalizationService.Instance["Assistant_AgentEditor_Inherit"];
        AgentModelChoices.Clear();
        foreach (var option in ModelOptions)
            AgentModelChoices.Add(new AiAgentChoice(option.Alias, option.Alias.Length == 0 ? inherit : option.Label));
        if (AgentModelChoices.All(c => c.Value.Length > 0)) AgentModelChoices.Insert(0, new AiAgentChoice(string.Empty, inherit));
        // Un modelo guardado que este proveedor no ofrece se conserva para no perderlo al guardar.
        if (_editingAgentId is { } id && AgentLibrary.Find(id) is { Model.Length: > 0 } agent
            && AgentModelChoices.All(c => !string.Equals(c.Value, agent.Model, StringComparison.OrdinalIgnoreCase)))
            AgentModelChoices.Add(new AiAgentChoice(agent.Model, agent.Model));

        AgentEffortChoices.Clear();
        AgentEffortChoices.Add(new AiAgentChoice(string.Empty, inherit));
        foreach (var effort in AiAgent.EffortValues)
            AgentEffortChoices.Add(new AiAgentChoice(effort, LocalizationService.Instance["Assistant_Effort_" + effort]));

        AgentWebChoices.Clear();
        AgentWebChoices.Add(new AiAgentChoice(string.Empty, inherit));
        AgentWebChoices.Add(new AiAgentChoice("on", LocalizationService.Instance["Assistant_AgentEditor_WebOn"]));
        AgentWebChoices.Add(new AiAgentChoice("off", LocalizationService.Instance["Assistant_AgentEditor_WebOff"]));
    }

    private void SelectAgentIcon(string name)
    {
        AgentEditorIcon = AiAgent.IconCatalog.Contains(name) ? name : AiAgent.DefaultIcon;
        foreach (var option in AgentIconOptions) option.IsSelected = option.Name == AgentEditorIcon;
    }

    /// <summary>Aplica un cambio a la biblioteca; un fallo se cuenta en el editor (si está abierto y se pide) o con
    /// un aviso, y la biblioteca en memoria ya ha vuelto a su estado anterior.</summary>
    private bool TryChangeAgents(Action change, bool reportInEditor = false)
    {
        try
        {
            change();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException
                                       or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            LogService.Warning("No se pudo guardar la biblioteca de agentes del asistente", ex);
            var message = ex is InvalidOperationException
                ? LocalizationService.Instance["Assistant_Agents_LibraryFull"]
                : LocalizationService.Instance["Assistant_Agents_SaveFailed"];
            if (reportInEditor && IsAgentEditorOpen)
            {
                AgentEditorError = message;
            }
            else
            {
                _notificationService.PushLocalized(LocalizedTextFormatter.Format("Assistant_Agents_SaveFailed_Title"),
                    LocalizedTextFormatter.Literal(message), NotificationSeverity.Error);
            }
            return false;
        }
    }

    private static string Counter(string? text, int max) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{(text ?? string.Empty).Trim().Length}/{max}");
}
