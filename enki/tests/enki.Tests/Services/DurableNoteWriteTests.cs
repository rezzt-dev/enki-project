using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

public sealed class DurableNoteWriteTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "enki-atomic-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void AtomicCommit_RechecksAfterFlushingAndCleansTemporaryOnConflict()
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "nota.md");
        File.WriteAllText(path, "original");
        var baseline = NoteDiskStamps.TryRead(path)!.Value;
        Assert.Throws<ExternalModificationException>(() => DurableFile.WriteAllBytesAtomic(path, [1, 2, 3], beforeCommit: () =>
        {
            Assert.Equal("original", File.ReadAllText(path));
            File.WriteAllText(path, "externa");
            if (NoteDiskStamps.Check(path, baseline, out _) != NoteDiskState.Unchanged)
                throw new ExternalModificationException(path, VaultExternalChangeKind.Modified);
        }));
        Assert.Equal("externa", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public void ExclusiveCreation_DoesNotReplaceAnOccupiedName()
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "nota.md");
        File.WriteAllText(path, "ajena");
        Assert.Throws<IOException>(() => DurableFile.WriteAllBytesAtomic(path, [1, 2, 3], overwrite: false));
        Assert.Equal("ajena", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task ConcurrentCheckedWriters_OnlyOneCanAdoptTheSameBaseline()
    {
        var vault = new VaultService(new SettingsService(_directory));
        vault.InitializeVault(Path.Combine(_directory, "vault"), seedWelcomeNote: false);
        var note = vault.CreateNote("Nota");
        var baseline = vault.ReadFromDisk(note.FullPath)!.Value.Stamp;
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() =>
        {
            try { vault.WriteContentChecked(note.Clone(), $"texto {i}", baseline); return true; }
            catch (ExternalModificationException) { return false; }
        })));
        Assert.Single(outcomes, success => success);
        Assert.StartsWith("texto ", File.ReadAllText(note.FullPath));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }
}
