using System;
using CommunityToolkit.Mvvm.ComponentModel;
using enki.Localization;
using enki.Models;
using Material.Icons;

namespace enki.ViewModels;

/// <summary>Agente de la biblioteca tal como lo enseñan la galería de la bienvenida, el selector de la cabecera y
/// la barra de conversaciones.</summary>
public sealed partial class AiAgentItemViewModel(AiAgent agent, int chatCount) : ObservableObject
{
    public AiAgent Agent { get; } = agent;
    public string Id => Agent.Id;
    public string Name => Agent.Name;
    public string Description => Agent.Description;
    public bool HasDescription => Agent.Description.Length > 0;
    public bool IsPinned => Agent.IsPinned;
    public MaterialIconKind IconKind => AiAgentIcons.Parse(Agent.Icon);

    /// <summary>Conversaciones de este vault que se empezaron con el agente.</summary>
    public int ChatCount { get; } = chatCount;

    public string ChatCountLabel => Plural.Get("Assistant_Agents_ChatCount", ChatCount, ChatCount);

    public string PinLabel => LocalizationService.Instance[IsPinned ? "Assistant_Agents_Unpin" : "Assistant_Agents_Pin"];

    /// <summary>Es el agente elegido para el chat que se va a empezar.</summary>
    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>Icono del editor de agentes.</summary>
public sealed partial class AiAgentIconOption(string name) : ObservableObject
{
    public string Name { get; } = name;
    public MaterialIconKind Kind { get; } = AiAgentIcons.Parse(name);

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>Opción de un desplegable del editor de agentes: valor guardado y texto visible.</summary>
public sealed record AiAgentChoice(string Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>Plantilla de partida del editor: rellena el formulario con una especificación de ejemplo que el usuario
/// adapta. No se guarda nada hasta que el usuario guarda el agente.</summary>
public sealed record AiAgentTemplate(string Key, string Icon)
{
    public string Name => LocalizationService.Instance[$"Assistant_AgentTemplate_{Key}_Name"];
    public string Description => LocalizationService.Instance[$"Assistant_AgentTemplate_{Key}_Description"];
    public string Instructions => LocalizationService.Instance[$"Assistant_AgentTemplate_{Key}_Instructions"].Replace("\\n", "\n", StringComparison.Ordinal);
    public string Starters => LocalizationService.Instance[$"Assistant_AgentTemplate_{Key}_Starters"];
    public MaterialIconKind IconKind => AiAgentIcons.Parse(Icon);

    public static AiAgentTemplate[] All { get; } =
    [
        new("Meeting", "ClipboardTextOutline"),
        new("Planner", "CalendarCheckOutline"),
        new("Editor", "Feather"),
        new("Researcher", "TextBoxSearchOutline"),
        new("Tasks", "FormatListChecks"),
        new("Tutor", "BookOpenPageVariantOutline")
    ];
}

public static class AiAgentIcons
{
    public static MaterialIconKind Parse(string? name) =>
        Enum.TryParse<MaterialIconKind>(name, out var kind) ? kind : MaterialIconKind.AccountTieOutline;
}
