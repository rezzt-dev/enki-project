using System;
using System.Collections.Generic;
using System.Linq;

namespace enki.Models;

/// <summary>Agente del asistente: una especificación reutilizable para un tipo de tarea concreto (redactar actas,
/// planificar la semana, revisar notas…). Reúne las instrucciones que fijan el prompt de sistema del chat, una
/// descripción, un icono, frases de inicio para la bienvenida y, opcionalmente, el modelo, la capacidad y el
/// acceso a la web con los que nacen sus chats. Se guarda en <c>%AppData%/Enki/ai/agents.json</c> (ver
/// <see cref="Services.AiAgentService"/>), junto a la personalidad y con los mismos permisos privados. Al empezar
/// un chat con un agente sus instrucciones se copian al chat (<see cref="AiChatSession.AgentInstructions"/>), igual
/// que las de una skill: editar o borrar el agente después no cambia conversaciones ya empezadas. Ver
/// <c>.docs/project-info/asistente-ia.md</c>, sección «agentes».</summary>
public sealed class AiAgent
{
    public const int MaxNameLength = 48;
    public const int MaxDescriptionLength = 200;
    public const int MaxInstructionsLength = 8_000;
    public const int MaxStarterLength = 240;
    public const int MaxStarters = 4;

    /// <summary>Icono por defecto de un agente nuevo o con un icono desconocido.</summary>
    public const string DefaultIcon = "AccountTieOutline";

    /// <summary>Iconos que ofrece el editor. Nombres de <c>Material.Icons.MaterialIconKind</c>; un archivo editado a
    /// mano con otro nombre vuelve a <see cref="DefaultIcon"/>.</summary>
    public static IReadOnlyList<string> IconCatalog { get; } =
    [
        "AccountTieOutline", "Brain", "PencilOutline", "Feather", "FileDocumentEditOutline", "BookOpenPageVariantOutline",
        "CalendarCheckOutline", "FormatListChecks", "ClipboardTextOutline", "TagMultipleOutline", "CompassOutline",
        "ChartBoxOutline", "CodeBraces", "FlaskOutline", "Palette", "TextBoxSearchOutline", "AccountGroupOutline",
        "ForumOutline"
    ];

    /// <summary>Capacidades válidas de <see cref="Effort"/>; las mismas que acepta el compositor.</summary>
    public static IReadOnlyList<string> EffortValues { get; } = ["low", "medium", "high"];

    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = string.Empty;

    /// <summary>Para qué sirve, en una frase: se enseña en la galería y en el selector.</summary>
    public string Description { get; set; } = string.Empty;

    public string Icon { get; set; } = DefaultIcon;

    /// <summary>Especificación del agente: rol, pasos, formato de salida y límites. Viaja en el prompt de sistema
    /// de cada chat que se empieza con él.</summary>
    public string Instructions { get; set; } = string.Empty;

    /// <summary>Peticiones de ejemplo que la bienvenida ofrece con el agente elegido. Rellenan el compositor,
    /// nunca envían solas.</summary>
    public List<string> Starters { get; set; } = [];

    /// <summary>Alias de modelo con el que nacen sus chats; vacío para el modelo elegido en Ajustes.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>Capacidad con la que nacen sus chats (<see cref="EffortValues"/>); <see langword="null"/> para la
    /// de por defecto.</summary>
    public string? Effort { get; set; }

    /// <summary>Acceso a la web con el que nacen sus chats; <see langword="null"/> para el de Ajustes.</summary>
    public bool? WebAccess { get; set; }

    /// <summary>Aparece primero en la galería y en la barra de conversaciones.</summary>
    public bool IsPinned { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    public bool IsValid => Name.Length > 0 && Instructions.Length > 0;

    public AiAgent Clone() => new()
    {
        Id = Id,
        Name = Name,
        Description = Description,
        Icon = Icon,
        Instructions = Instructions,
        Starters = [.. Starters],
        Model = Model,
        Effort = Effort,
        WebAccess = WebAccess,
        IsPinned = IsPinned,
        CreatedUtc = CreatedUtc,
        UpdatedUtc = UpdatedUtc
    };

    /// <summary>Sanea valores imposibles de un archivo editado a mano o de otra versión.</summary>
    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(Id)) Id = Guid.NewGuid().ToString("N");
        Name = AiPersona.CleanName(Name);
        if (Name.Length > MaxNameLength) Name = Name[..MaxNameLength].TrimEnd();
        Description = SingleLine(Description, MaxDescriptionLength);
        Icon = IconCatalog.Contains(Icon) ? Icon : DefaultIcon;
        Instructions = AiPersona.CleanText(Instructions, MaxInstructionsLength);
        Starters = (Starters ?? [])
            .Select(starter => SingleLine(starter, MaxStarterLength))
            .Where(starter => starter.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Take(MaxStarters)
            .ToList();
        Model = (Model ?? string.Empty).Trim();
        Effort = Effort is { } effort && EffortValues.Contains(effort) ? effort : null;
    }

    /// <summary>Texto en una sola línea, sin espacios sobrantes y recortado al límite.</summary>
    public static string SingleLine(string? text, int maxLength)
    {
        var singleLine = string.Join(' ', (text ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return AiPersona.CleanText(singleLine, maxLength);
    }
}
