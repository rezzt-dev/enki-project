using System;
using System.IO;
using System.Text.Json.Nodes;
using enki.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.Services;

/// <summary>Un mismo vault no puede estar abierto en dos instancias de Enki. Dos <see cref="VaultInstanceLock"/>
/// sobre la misma carpeta de bloqueos se comportan entre sí como dos procesos.</summary>
public sealed class VaultInstanceLockTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-vault-lock-" + Guid.NewGuid().ToString("N"));
    private readonly string _vaultA;
    private readonly string _vaultB;
    private readonly VaultInstanceLock _first;
    private readonly VaultInstanceLock _second;

    public VaultInstanceLockTests()
    {
        _vaultA = Directory.CreateDirectory(Path.Combine(_root, "a")).FullName;
        _vaultB = Directory.CreateDirectory(Path.Combine(_root, "b")).FullName;
        _first = new VaultInstanceLock(Path.Combine(_root, "locks"));
        _second = new VaultInstanceLock(Path.Combine(_root, "locks"));
    }

    public void Dispose()
    {
        _first.Dispose();
        _second.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private SettingsService NewSettings(VaultInstanceLock vaultLock) =>
        new(Path.Combine(_root, "config"), null, vaultLock);

    private string? SavedVaultPath() =>
        (string?)JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "config", "settings.json")))!["VaultPath"];

    [Fact]
    public void SameVault_IsRefusedToTheSecondInstance_ButAnotherVaultIsNot()
    {
        Assert.True(_first.TryClaim(_vaultA));
        Assert.True(_first.TryClaim(_vaultA));

        Assert.False(_second.TryClaim(_vaultA));
        Assert.True(_second.IsHeldElsewhere(_vaultA));
        Assert.False(_first.IsHeldElsewhere(_vaultA));
        Assert.True(_second.TryClaim(_vaultB));
    }

    [Fact]
    public void SwitchingVault_ReleasesThePreviousOne_AndARefusedSwitchKeepsIt()
    {
        Assert.True(_first.TryClaim(_vaultA));
        Assert.True(_second.TryClaim(_vaultB));

        Assert.False(_first.TryClaim(_vaultB));
        Assert.True(_first.Holds(_vaultA));
        Assert.False(_second.TryClaim(_vaultA));

        _second.Dispose();
        Assert.True(_first.TryClaim(_vaultB));
        Assert.False(_second.IsHeldElsewhere(_vaultA));
        Assert.True(_second.TryClaim(_vaultA));
    }

    [Fact]
    public void DifferentSpellingsOfTheSameFolder_AreTheSameVault()
    {
        Assert.True(_first.TryClaim(_vaultA));

        Assert.False(_second.TryClaim(_vaultA + Path.DirectorySeparatorChar));
        Assert.False(_second.TryClaim(Path.Combine(_vaultB, "..", "a")));

        if (OperatingSystem.IsWindows()) return; // crear enlaces simbólicos exige permisos especiales
        var link = Path.Combine(_root, "enlace");
        Directory.CreateSymbolicLink(link, _root);
        Assert.False(_second.TryClaim(Path.Combine(link, "a")));
    }

    [Fact]
    public void SecondInstance_StartsWithoutAVault_AndWritesNothingToTheOneInUse()
    {
        var firstSettings = NewSettings(_first);
        new VaultService(firstSettings).SetVaultPath(_vaultA);
        firstSettings.Settings.Language = "es-ES";
        firstSettings.Save();
        var vaultSettings = Path.Combine(_vaultA, ".enki", "settings.json");
        var before = File.ReadAllText(vaultSettings);

        var settings = NewSettings(_second);
        settings.Settings.Language = "fr-FR";
        settings.Save();

        Assert.Equal(_vaultA, settings.VaultInUsePath);
        Assert.False(StartupGate.OpensShellDirectly(settings));
        Assert.False(new VaultService(settings).IsVaultConfigured);
        Assert.Equal(before, File.ReadAllText(vaultSettings));
        Assert.Equal(_vaultA, SavedVaultPath());
    }

    [Fact]
    public void SecondInstance_KeepsTheUsersLanguage_AndCanOpenAnotherVault()
    {
        var firstSettings = NewSettings(_first);
        new VaultService(firstSettings).SetVaultPath(_vaultA);
        firstSettings.Settings.Language = "es-ES";
        firstSettings.Save();

        var settings = NewSettings(_second);
        var vault = new VaultService(settings);
        Assert.Equal("es-ES", settings.Settings.Language);

        Assert.Throws<VaultInUseException>(() => vault.InitializeVault(_vaultA, seedWelcomeNote: true));
        Assert.False(vault.IsVaultConfigured);
        Assert.Empty(Directory.GetFiles(_vaultA, "*.md"));

        vault.SetVaultPath(_vaultB);
        Assert.Null(settings.VaultInUsePath);
        Assert.Equal(_vaultB, vault.VaultPath);
        Assert.Equal(_vaultB, SavedVaultPath());
        Assert.True(_second.Holds(_vaultB));
    }

    [Fact]
    public void SecondInstance_CanOpenTheSavedVault_OnceTheOtherReleasesIt()
    {
        var firstSettings = NewSettings(_first);
        new VaultService(firstSettings).SetVaultPath(_vaultA);
        var settings = NewSettings(_second);
        firstSettings.Settings.Language = "de-DE";
        firstSettings.Save();
        _first.Dispose();

        new VaultService(settings).SetVaultPath(_vaultA);

        Assert.Null(settings.VaultInUsePath);
        Assert.Equal(_vaultA, settings.Settings.VaultPath);
        Assert.Equal("de-DE", settings.Settings.Language);
    }

    [Fact]
    public void SwitchingToAVaultInUse_LeavesTheCurrentOneOpen()
    {
        var vault = new VaultService(NewSettings(_first));
        vault.SetVaultPath(_vaultA);
        Assert.True(_second.TryClaim(_vaultB));

        Assert.Throws<VaultInUseException>(() => vault.SetVaultPath(_vaultB));

        Assert.Equal(_vaultA, vault.VaultPath);
        Assert.Equal(_vaultA, SavedVaultPath());
        Assert.True(_first.Holds(_vaultA));
    }

    [Fact]
    public void VaultSwitcher_ShowsAVaultInUseAsUnavailable()
    {
        var settings = NewSettings(_first);
        var vault = new VaultService(settings);
        vault.SetVaultPath(_vaultB);
        vault.SetVaultPath(_vaultA);
        Assert.True(_second.TryClaim(_vaultB));

        var switcher = new VaultSwitcherViewModel(settings, vault, _ => System.Threading.Tasks.Task.FromResult(false),
            () => System.Threading.Tasks.Task.FromResult<string?>(null));
        switcher.Refresh();

        Assert.True(switcher.Recents[0].IsAvailable);
        Assert.False(switcher.Recents[1].IsAvailable);
        Assert.NotEmpty(switcher.Recents[1].UnavailableReason);
    }
}
