using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using enki.Models;
using enki.Services;
using enki.Tests.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.ViewModels;

/// <summary>Agentes del asistente y organización de la barra de conversaciones. Contra el CLI falso, así que no se
/// ejecutan en Windows.</summary>
public sealed class AssistantViewModelAgentsTests : IDisposable
{
    private readonly string _storageDirectory =
        Path.Combine(Path.GetTempPath(), "enki-tests-" + Guid.NewGuid().ToString("N"));

    private readonly FakeClaudeCli _fake = new();
    private SettingsService _settings = null!;
    private AiChatService _chats = null!;

    public void Dispose()
    {
        _fake.Dispose();
        if (Directory.Exists(_storageDirectory)) Directory.Delete(_storageDirectory, recursive: true);
    }

    private async Task<AssistantViewModel> CreateAsync()
    {
        _settings = new SettingsService(_storageDirectory);
        _settings.Settings.Ai.ClaudeCliPath = _fake.ExecutablePath;
        _settings.Settings.Ai.ConsentAcceptedUtc = DateTime.UtcNow;
        _settings.Settings.Ai.Enabled = true;
        var vault = new VaultService(_settings);
        vault.InitializeVault(Path.Combine(_storageDirectory, "vault"), seedWelcomeNote: false);
        _chats = new AiChatService(_storageDirectory);
        var vm = new AssistantViewModel(new ClaudeCliService(_settings, _storageDirectory), _chats, _settings, vault,
            new NotificationService(_settings, Path.Combine(_storageDirectory, "notifications")),
            sessionService: new SessionService(vault), dispatch: action => action(), vaultIdentity: _ => "vault-uno");
        await vm.Cli.RefreshAsync();
        return vm;
    }

    private static async Task SendAsync(AssistantViewModel vm, string text)
    {
        vm.DraftText = text;
        await vm.SendCommand.ExecuteAsync(null);
    }

    private AiAgent SaveAgent(string name, string instructions = "Eres el secretario de la reunión.", params string[] starters) =>
        _chats.Agents.Save(new AiAgent { Name = name, Instructions = instructions, Icon = "ClipboardTextOutline", Starters = [.. starters], Effort = "high" });

    [Fact]
    public async Task PickedAgent_SetsWelcomeAndDefaults_AndItsSpecificationTravelsInTheSystemPrompt()
    {
        if (OperatingSystem.IsWindows()) return;
        var vm = await CreateAsync();
        SaveAgent("Actas", "Eres el secretario de la reunión.", "Redacta el acta");
        Assert.Single(vm.AgentItems);

        vm.PickAgentCommand.Execute(vm.AgentItems[0]);

        Assert.True(vm.HasActiveAgent);
        Assert.False(vm.ShowGenericWelcome);
        Assert.Equal("Actas", vm.AgentButtonLabel);
        Assert.Equal(["Redacta el acta"], vm.ActiveAgentStarters);
        Assert.Equal("high", vm.SelectedEffort);
        Assert.True(vm.AgentItems[0].IsSelected);

        vm.UseAgentStarterCommand.Execute("Redacta el acta");
        Assert.Equal("Redacta el acta", vm.DraftText);
        await vm.SendCommand.ExecuteAsync(null);

        Assert.Contains("## Agent: Actas", _fake.SystemPrompt(0));
        Assert.Contains("Eres el secretario de la reunión.", _fake.SystemPrompt(0));
        var saved = new AiChatService(_storageDirectory).Sessions.Single();
        Assert.Equal("Actas", saved.AgentName);
        Assert.Equal("Eres el secretario de la reunión.", saved.AgentInstructions);
        Assert.False(vm.CanPickAgent);
    }

    [Fact]
    public async Task EditingOrDeletingTheAgent_DoesNotChangeAStartedChat()
    {
        if (OperatingSystem.IsWindows()) return;
        var vm = await CreateAsync();
        var agent = SaveAgent("Actas");
        vm.PickAgentCommand.Execute(vm.AgentItems[0]);
        await SendAsync(vm, "uno");

        var edited = agent.Clone();
        edited.Instructions = "Otra cosa.";
        _chats.Agents.Save(edited);
        await SendAsync(vm, "dos");
        Assert.Contains("Eres el secretario de la reunión.", _fake.SystemPrompt(1));

        _chats.Agents.Delete(agent.Id);
        Assert.Empty(vm.AgentItems);
        Assert.Equal("Actas", vm.ActiveAgentName);
    }

    [Fact]
    public async Task DraftAgent_SurvivesSwitchingChats_AndAgentFromAnotherChatStartsANewOne()
    {
        if (OperatingSystem.IsWindows()) return;
        var vm = await CreateAsync();
        SaveAgent("Actas");
        await SendAsync(vm, "chat sin agente");
        Assert.False(vm.IsDraft);

        // Elegir agente en un chat empezado abre un chat nuevo con él.
        vm.PickAgentCommand.Execute(vm.AgentItems[0]);
        Assert.True(vm.IsDraft);
        Assert.Equal("Actas", vm.ActiveAgentName);

        vm.SelectSessionCommand.Execute(vm.Sessions.Single());
        Assert.Null(vm.ActiveAgentName);
        vm.NewChatCommand.Execute(null);
        Assert.Equal("Actas", vm.ActiveAgentName);
    }

    [Fact]
    public async Task Editor_CreatesFromTemplate_AndSaveAndUseStartsTheChat()
    {
        if (OperatingSystem.IsWindows()) return;
        var vm = await CreateAsync();
        vm.NewAgentCommand.Execute(null);
        Assert.True(vm.IsAgentEditorOpen);
        Assert.False(vm.SaveAgentCommand.CanExecute(null));

        vm.ApplyAgentTemplateCommand.Execute(AiAgentTemplate.All[0]);
        Assert.True(vm.SaveAgentCommand.CanExecute(null));
        Assert.Contains("\n", vm.AgentEditorInstructions);
        Assert.NotEmpty(vm.AgentEditorStarter1);
        vm.SaveAndUseAgentCommand.Execute(null);

        Assert.False(vm.IsAgentEditorOpen);
        var agent = Assert.Single(_chats.Agents.Agents);
        Assert.Equal(AiAgentTemplate.All[0].Icon, agent.Icon);
        Assert.Equal(agent.Name, vm.ActiveAgentName);
        Assert.Equal(agent.Starters.Count, vm.ActiveAgentStarters.Count);
    }

    [Fact]
    public async Task PinnedChats_GoFirst_AndFiltersNarrowTheList()
    {
        if (OperatingSystem.IsWindows()) return;
        var vm = await CreateAsync();
        SaveAgent("Actas");
        await SendAsync(vm, "primero");
        vm.NewChatCommand.Execute(null);
        vm.PickAgentCommand.Execute(vm.AgentItems[0]);
        await SendAsync(vm, "con agente");

        var first = vm.Sessions.Single(s => s.Session.Messages[0].Text == "primero");
        vm.TogglePinSessionCommand.Execute(first);

        Assert.True(new AiChatService(_storageDirectory).Sessions.Single(s => s.Messages[0].Text == "primero").IsPinned);
        Assert.Equal("primero", vm.ChatGroups[0].Chats.Single().Session.Messages[0].Text);
        Assert.True(vm.HasHistoryFilters);

        var agentFilter = vm.HistoryFilters.Single(f => f.Label == "Actas");
        vm.SelectHistoryFilterCommand.Execute(agentFilter);
        Assert.Equal("con agente", vm.Sessions.Single().Session.Messages[0].Text);
        Assert.True(vm.HistoryFilters.Single(f => f.Label == "Actas").IsActive);

        vm.SelectHistoryFilterCommand.Execute(vm.HistoryFilters[0]);
        Assert.Equal(2, vm.Sessions.Count);
    }

    [Fact]
    public async Task GroupByDate_IsRememberedAndGroupsByRecency()
    {
        if (OperatingSystem.IsWindows()) return;
        var vm = await CreateAsync();
        await SendAsync(vm, "hoy");
        var old = new AiChatSession { VaultId = "vault-uno", Title = "antiguo", UpdatedUtc = DateTime.UtcNow.AddDays(-3) };
        old.Messages.Add(new AiChatMessage { Role = AiChatRole.User, Text = "antiguo" });
        _chats.Save(old);
        // Guardar toca la fecha; se fuerza de nuevo para simular un chat de hace días.
        old.UpdatedUtc = DateTime.UtcNow.AddDays(-3);
        vm.ToggleHistoryGroupingCommand.Execute(null);

        Assert.True(_settings.Settings.Ai.HistoryGroupByDate);
        Assert.Equal(2, vm.ChatGroups.Count);
        Assert.Equal("hoy", vm.ChatGroups[0].Chats.Single().Session.Messages[0].Text);
        Assert.Equal("antiguo", vm.ChatGroups[1].Chats.Single().Title);
    }
}
