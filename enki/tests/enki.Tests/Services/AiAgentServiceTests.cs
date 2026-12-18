using System;
using System.IO;
using System.Linq;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using Material.Icons;
using Xunit;

namespace enki.Tests.Services;

public sealed class AiAgentServiceTests : IDisposable
{
    private readonly string _storageDirectory =
        Path.Combine(Path.GetTempPath(), "enki-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_storageDirectory)) Directory.Delete(_storageDirectory, recursive: true);
    }

    private static AiAgent Agent(string name, string instructions = "Haz actas.") => new() { Name = name, Instructions = instructions };

    [Fact]
    public void Save_CleansPersistsAndAnnounces()
    {
        var service = new AiAgentService(_storageDirectory);
        var changes = 0;
        service.AgentsChanged += () => changes++;

        var saved = service.Save(new AiAgent
        {
            Name = "  Actas \n de reunión ",
            Description = " Convierte\napuntes en actas ",
            Icon = "NoExiste",
            Instructions = "  Eres el secretario.\r\nUsa listas.  ",
            Starters = ["  uno ", "", "uno", "dos", "tres", "cuatro", "cinco"],
            Effort = "turbo"
        });

        Assert.Equal(1, changes);
        var reloaded = new AiAgentService(_storageDirectory).Agents.Single();
        Assert.Equal(saved.Id, reloaded.Id);
        Assert.Equal("Actas de reunión", reloaded.Name);
        Assert.Equal("Convierte apuntes en actas", reloaded.Description);
        Assert.Equal(AiAgent.DefaultIcon, reloaded.Icon);
        Assert.Equal("Eres el secretario.\nUsa listas.", reloaded.Instructions);
        Assert.Equal(["uno", "dos", "tres", "cuatro"], reloaded.Starters);
        Assert.Null(reloaded.Effort);
        Assert.True(File.Exists(Path.Combine(_storageDirectory, "ai", "agents.json")));
    }

    [Fact]
    public void Save_WithoutNameOrInstructions_IsRejected()
    {
        var service = new AiAgentService(_storageDirectory);
        Assert.Throws<ArgumentException>(() => service.Save(Agent("  ")));
        Assert.Throws<ArgumentException>(() => service.Save(Agent("Nombre", "  ")));
        Assert.Empty(service.Agents);
    }

    [Fact]
    public void Save_ExistingId_UpdatesInPlace()
    {
        var service = new AiAgentService(_storageDirectory);
        var saved = service.Save(Agent("Planificador"));
        var edited = saved.Clone();
        edited.Name = "Planificador semanal";

        service.Save(edited);

        var only = Assert.Single(new AiAgentService(_storageDirectory).Agents);
        Assert.Equal("Planificador semanal", only.Name);
        Assert.Equal(saved.CreatedUtc, only.CreatedUtc);
    }

    [Fact]
    public void Agents_ArePinnedFirstThenByName()
    {
        var service = new AiAgentService(_storageDirectory);
        service.Save(Agent("Beta"));
        var zeta = service.Save(Agent("Zeta"));
        service.Save(Agent("alfa"));

        service.SetPinned(zeta.Id, true);

        Assert.Equal(["Zeta", "alfa", "Beta"], service.Agents.Select(a => a.Name));
        Assert.True(new AiAgentService(_storageDirectory).Find(zeta.Id)!.IsPinned);
    }

    [Fact]
    public void Duplicate_CreatesAnUnpinnedCopy_AndDeleteRemovesOnlyTheOriginal()
    {
        var service = new AiAgentService(_storageDirectory);
        var original = service.Save(Agent("Editor"));
        service.SetPinned(original.Id, true);

        var copy = service.Duplicate(original.Id, "Editor (copia)");
        service.Delete(original.Id);

        var only = Assert.Single(new AiAgentService(_storageDirectory).Agents);
        Assert.Equal(copy.Id, only.Id);
        Assert.Equal("Editor (copia)", only.Name);
        Assert.False(only.IsPinned);
        Assert.Equal(original.Instructions, only.Instructions);
    }

    [Fact]
    public void FullLibrary_RejectsNewAgents()
    {
        var service = new AiAgentService(_storageDirectory);
        for (var i = 0; i < AiAgentService.MaxAgents; i++) service.Save(Agent("Agente " + i));
        Assert.Throws<InvalidOperationException>(() => service.Save(Agent("Uno más")));
        Assert.Equal(AiAgentService.MaxAgents, service.Agents.Count);
    }

    [Fact]
    public void UnreadableFile_StartsEmpty()
    {
        Directory.CreateDirectory(Path.Combine(_storageDirectory, "ai"));
        File.WriteAllText(Path.Combine(_storageDirectory, "ai", "agents.json"), "{ no es json");
        Assert.Empty(new AiAgentService(_storageDirectory).Agents);
    }

    [Fact]
    public void IconCatalog_AndTemplates_UseRealIcons()
    {
        foreach (var name in AiAgent.IconCatalog.Concat(AiAgentTemplate.All.Select(t => t.Icon)))
            Assert.True(Enum.TryParse<MaterialIconKind>(name, out _), name);
        Assert.All(AiAgentTemplate.All, t => Assert.Contains(t.Icon, AiAgent.IconCatalog));
    }

    [Fact]
    public void DeleteAllChats_KeepsAgents()
    {
        var chats = new AiChatService(_storageDirectory);
        chats.Agents.Save(Agent("Tutor"));
        chats.DeleteAll();
        Assert.Single(new AiChatService(_storageDirectory).Agents.Agents);
    }
}
