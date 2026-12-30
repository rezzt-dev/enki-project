using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using enki.Models;

namespace enki.Services;

/// <summary>Biblioteca de agentes del asistente (<see cref="AiAgent"/>) en <c>%AppData%/Enki/ai/agents.json</c>
/// (<c>.devdata/ai/agents.json</c> en Debug), junto al historial y la personalidad y con los mismos permisos
/// privados. Mismo contrato que <see cref="AiPersonaService"/>: cada cambio se guarda en el momento y, si el disco
/// falla, la biblioteca en memoria vuelve a lo que había y la excepción sube para que el llamador avise. Ver
/// <c>.docs/project-info/asistente-ia.md</c>, sección «agentes».</summary>
public sealed class AiAgentService
{
    /// <summary>Tope de agentes: la galería y la barra de conversaciones están pensadas para una biblioteca
    /// personal, no para un catálogo.</summary>
    public const int MaxAgents = 60;

    private readonly string _path;
    private List<AiAgent>? _agents;

    /// <summary>Se dispara tras guardar cualquier cambio de la biblioteca.</summary>
    public event Action? AgentsChanged;

    /// <param name="storageDirectory">Sustituye a <c>%AppData%/Enki</c> como raíz — para los tests.</param>
    public AiAgentService(string? storageDirectory = null)
    {
        _path = Path.Combine(storageDirectory ?? AppDataDirectory.Resolve(), "ai", "agents.json");
    }

    /// <summary>Agentes guardados: los fijados primero y, dentro de cada grupo, por nombre. Se leen de disco la
    /// primera vez que se piden.</summary>
    public IReadOnlyList<AiAgent> Agents => Ordered(_agents ??= Load());

    public AiAgent? Find(string? id) => id is null ? null : (_agents ??= Load()).FirstOrDefault(a => a.Id == id);

    private List<AiAgent> Load()
    {
        if (!File.Exists(_path) || !JsonFileStore.TryLoad<AiAgentLibrary>(_path, out var library) || library is null)
            return [];
        var agents = new List<AiAgent>();
        foreach (var agent in library.Agents ?? [])
        {
            if (agent is null) continue;
            agent.Normalize();
            if (agent.IsValid && agents.All(a => a.Id != agent.Id)) agents.Add(agent);
        }
        return agents.Take(MaxAgents).ToList();
    }

    private static List<AiAgent> Ordered(IEnumerable<AiAgent> agents) => agents
        .OrderByDescending(a => a.IsPinned)
        .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    /// <summary>Crea o actualiza un agente con los valores de <paramref name="agent"/> (se guarda una copia
    /// saneada). Devuelve la copia guardada. Lanza <see cref="ArgumentException"/> si le falta nombre o
    /// instrucciones, <see cref="InvalidOperationException"/> si la biblioteca está llena, y
    /// <see cref="IOException"/>, <see cref="UnauthorizedAccessException"/> o <see cref="TimeoutException"/> si no
    /// se puede guardar.</summary>
    public AiAgent Save(AiAgent agent)
    {
        var agents = _agents ??= Load();
        var clean = agent.Clone();
        clean.Normalize();
        if (!clean.IsValid) throw new ArgumentException("El agente necesita nombre e instrucciones.", nameof(agent));

        var index = agents.FindIndex(a => a.Id == clean.Id);
        if (index < 0 && agents.Count >= MaxAgents) throw new InvalidOperationException("La biblioteca de agentes está llena.");
        clean.UpdatedUtc = DateTime.UtcNow;
        if (index < 0) clean.CreatedUtc = clean.UpdatedUtc;

        var previous = index >= 0 ? agents[index] : null;
        if (previous is not null) agents[index] = clean;
        else agents.Add(clean);
        SaveOrRollback(() =>
        {
            if (previous is not null) agents[agents.FindIndex(a => a.Id == clean.Id)] = previous;
            else agents.Remove(clean);
        });
        return clean;
    }

    /// <summary>Borra un agente. Los chats que se empezaron con él conservan sus instrucciones. Mismas excepciones
    /// de disco que <see cref="Save"/>.</summary>
    public void Delete(string id)
    {
        var agents = _agents ??= Load();
        var index = agents.FindIndex(a => a.Id == id);
        if (index < 0) return;
        var removed = agents[index];
        agents.RemoveAt(index);
        SaveOrRollback(() => agents.Insert(Math.Min(index, agents.Count), removed));
    }

    /// <summary>Copia un agente con un nombre nuevo (<paramref name="copyName"/>) y sin fijar.</summary>
    public AiAgent Duplicate(string id, string copyName)
    {
        var source = Find(id) ?? throw new KeyNotFoundException(id);
        var copy = source.Clone();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name = copyName;
        copy.IsPinned = false;
        return Save(copy);
    }

    /// <summary>Fija o desfija un agente en la galería.</summary>
    public void SetPinned(string id, bool pinned)
    {
        if (Find(id) is not { } agent || agent.IsPinned == pinned) return;
        agent.IsPinned = pinned;
        SaveOrRollback(() => agent.IsPinned = !pinned);
    }

    private void SaveOrRollback(Action rollback)
    {
        try
        {
            PrivateDataPermissions.EnsurePrivateDirectory(Path.GetDirectoryName(_path)!);
            JsonFileStore.Save(_path, new AiAgentLibrary { Agents = _agents ?? [] });
        }
        catch
        {
            rollback();
            throw;
        }
        AgentsChanged?.Invoke();
    }

    /// <summary>Forma del archivo: un objeto con la lista, para poder añadir campos sin romper los ya guardados.</summary>
    internal sealed class AiAgentLibrary
    {
        public List<AiAgent> Agents { get; set; } = [];
    }
}
