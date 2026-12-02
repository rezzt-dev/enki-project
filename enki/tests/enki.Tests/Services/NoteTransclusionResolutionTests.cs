using System;
using System.IO;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

public sealed class NoteTransclusionResolutionTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "enki-transclusion-" + Guid.NewGuid().ToString("N"));

    private VaultService Vault()
    {
        var vault = new VaultService(new SettingsService(_directory));
        vault.InitializeVault(Path.Combine(_directory, "vault"), seedWelcomeNote: false);
        return vault;
    }

    [Fact]
    public void CyclicNotes_StopBeforeReadingTheAncestorAgain()
    {
        var vault = Vault();
        var a = vault.CreateNote("A", initialContent: "![[B]]");
        var b = vault.CreateNote("B", initialContent: "![[A]]");
        var service = new NoteTransclusionService(vault);
        var first = service.Resolve("B", [a, b], [a.FullPath]);
        Assert.Equal(NoteTransclusionStatus.Resolved, first.Status);
        var cycle = service.Resolve("A", [a, b], first.Ancestry);
        Assert.Equal(NoteTransclusionStatus.Cycle, cycle.Status);
        Assert.Empty(cycle.Markdown);
        Assert.Equal(NoteTransclusionStatus.DepthLimit, service.Resolve("A", [a, b], ["1", "2", "3", "4", "5"]).Status);
    }

    [Fact]
    public void LockedSession_DoesNotExposeTheReferencedNote()
    {
        var vault = Vault();
        var sessions = new SessionService(vault);
        var (session, _) = sessions.CreateEncrypted("Privada", "clave de prueba");
        var note = vault.CreateNote("Secreto", session.RootPath, "contenido privado");
        sessions.Lock(session);
        var result = new NoteTransclusionService(vault).Resolve("Secreto", [note]);
        Assert.Equal(NoteTransclusionStatus.Locked, result.Status);
        Assert.Empty(result.Markdown);
    }

    [Fact]
    public void SectionExtraction_DoesNotMistakeCodeForHeadingsOrSectionBoundaries()
    {
        const string text = "```md\n# Destino\nfalso\n```\n# Destino\nreal\n```md\n# Ejemplo\n```\nfinal\n# Siguiente\nfuera";
        Assert.True(NoteTransclusionService.TryExtractSection(text, "Destino", out var section));
        Assert.Equal("# Destino\nreal\n```md\n# Ejemplo\n```\nfinal", section);
    }

    [Fact]
    public void BlockExtraction_DoesNotResolveIdentifiersInsideCode()
    {
        Assert.True(NoteTransclusionService.TryExtractBlock("```\nfalso ^id\n```\nreal ^id", "id", out var block));
        Assert.Equal("real", block);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }
}
