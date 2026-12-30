using System;
using System.IO;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

public sealed class LinuxDesktopIconTests : IDisposable
{
    private const string Entry =
        "[Desktop Entry]\nName=Enki\nExec=enki %U\nIcon=enki\nStartupWMClass=enki\n\n[Desktop Action New]\nIcon=nueva\n";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-tests-" + Guid.NewGuid().ToString("N"));
    private int _refreshes;

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private string UserEntry => Path.Combine(_root, "home", "applications", "enki.desktop");
    private string SystemEntry => Path.Combine(_root, "system", "applications", "enki.desktop");
    private string Icons => Path.Combine(_root, "home", "enki-taskbar-icon");

    private LinuxDesktopIcon Create() =>
        new(Path.Combine(_root, "home"), [Path.Combine(_root, "system")], () => _refreshes++);

    private static void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Entry);
    }

    [Fact]
    public void UserEntry_IsChangedAndRestoredExactly()
    {
        Write(UserEntry);
        var desktop = Create();

        desktop.Apply([1, 2, 3]);
        desktop.Apply([4, 5, 6]);
        desktop.Apply([4, 5, 6]);

        var icon = Assert.Single(Directory.GetFiles(Icons));
        Assert.Equal(new byte[] { 4, 5, 6 }, File.ReadAllBytes(icon));
        var text = File.ReadAllText(UserEntry);
        Assert.Contains($"\nIcon={icon}\n", text);
        Assert.Contains("\nIcon=nueva\n", text);
        Assert.Equal(2, _refreshes);

        desktop.Restore();
        Assert.Equal(Entry, File.ReadAllText(UserEntry));
        Assert.False(Directory.Exists(Icons));
    }

    [Fact]
    public void SystemEntry_IsOverriddenWithoutTouchingIt()
    {
        Write(SystemEntry);
        var desktop = Create();

        desktop.Apply([1, 2, 3]);
        Assert.Contains("Exec=enki %U", File.ReadAllText(UserEntry));
        Assert.Equal(Entry, File.ReadAllText(SystemEntry));

        desktop.Restore();
        Assert.False(File.Exists(UserEntry));
    }

    [Fact]
    public void WithoutAnyEntry_NothingIsWritten()
    {
        Create().Apply([1]);
        Assert.False(Directory.Exists(_root));
    }

    [Fact]
    public void Restore_LeavesAnUntouchedEntryAlone()
    {
        Write(UserEntry);
        Create().Restore();
        Assert.Equal(Entry, File.ReadAllText(UserEntry));
        Assert.Equal(0, _refreshes);
    }
}
