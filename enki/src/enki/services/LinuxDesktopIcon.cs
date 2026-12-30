using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace enki.Services;

/// <summary>
/// Lleva el icono elegido en Ajustes a la entrada <c>enki.desktop</c> del usuario. En Linux no basta con
/// cambiar el icono de la ventana: cuando el escritorio reconoce la aplicación por su <c>StartupWMClass</c>
/// (KDE Plasma, GNOME), la barra de tareas pinta el <c>Icon=</c> de esa entrada e ignora el de la ventana.
///
/// <para>Solo se escribe en la carpeta de datos del usuario y siempre de forma reversible: el icono original
/// queda anotado en la propia entrada (<see cref="OriginalIconKey"/>), y si Enki venía de un paquete del
/// sistema se crea una copia marcada (<see cref="OverrideKey"/>) que <see cref="Restore"/> borra. Sin
/// ninguna entrada instalada no se hace nada: ahí el escritorio ya usa el icono de la ventana.</para>
/// </summary>
public sealed class LinuxDesktopIcon
{
    private const string EntryName = "enki.desktop";
    private const string GroupHeader = "[Desktop Entry]";
    private const string IconKey = "Icon";
    private const string OriginalIconKey = "X-Enki-OriginalIcon";
    private const string OverrideKey = "X-Enki-Override";

    private readonly object _gate = new();
    private readonly string _iconDirectory;
    private readonly string _userEntry;
    private readonly string[] _systemEntries;
    private readonly Action _refresh;

    /// <summary>La integración con el escritorio real, o <c>null</c> fuera de Linux y en las pruebas: solo
    /// la crea <c>Program.Main</c>, para que ningún test pueda tocar el menú de quien lo ejecuta.</summary>
    public static LinuxDesktopIcon? Current { get; private set; }

    public LinuxDesktopIcon(string dataHome, IEnumerable<string> systemDataDirectories, Action refresh)
    {
        // Fuera de la carpeta de instalación (~/.local/share/enki), que se reemplaza en cada actualización.
        _iconDirectory = Path.Combine(dataHome, "enki-taskbar-icon");
        _userEntry = Path.Combine(dataHome, "applications", EntryName);
        _systemEntries = systemDataDirectories.Select(d => Path.Combine(d, "applications", EntryName)).ToArray();
        _refresh = refresh;
    }

    public static void EnableForCurrentUser()
    {
        if (!OperatingSystem.IsLinux()) return;
        var dataHome = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(dataHome)) return;

        var dataDirs = Environment.GetEnvironmentVariable("XDG_DATA_DIRS");
        if (string.IsNullOrWhiteSpace(dataDirs)) dataDirs = "/usr/local/share:/usr/share";
        Current = new LinuxDesktopIcon(dataHome, dataDirs.Split(':', StringSplitOptions.RemoveEmptyEntries),
            () => Task.Run(() => RefreshDesktop(Path.Combine(dataHome, "applications"))));
    }

    /// <summary>Pone <paramref name="png"/> como icono de la entrada. No reescribe nada si ya lo era.</summary>
    public void Apply(byte[] png)
    {
        lock (_gate)
        {
            try
            {
                var current = File.Exists(_userEntry) ? File.ReadAllLines(_userEntry).ToList() : null;
                var isOverride = current is null || GetValue(current, OverrideKey) is not null;
                var systemEntry = isOverride ? _systemEntries.FirstOrDefault(File.Exists) : null;
                // La copia de una entrada del sistema se rehace desde ella, para no congelar una versión vieja.
                var lines = systemEntry is not null ? File.ReadAllLines(systemEntry).ToList() : current?.ToList();
                if (lines is null || !lines.Contains(GroupHeader)) return;

                // El nombre depende del contenido: con uno fijo, el escritorio seguiría enseñando el icono
                // anterior desde su caché.
                var iconPath = Path.Combine(_iconDirectory,
                    Convert.ToHexString(SHA256.HashData(png))[..16].ToLowerInvariant() + ".png");
                if (systemEntry is not null) SetValue(lines, OverrideKey, "true");
                if (GetValue(lines, OriginalIconKey) is null)
                    SetValue(lines, OriginalIconKey, GetValue(lines, IconKey) ?? "enki");
                SetValue(lines, IconKey, iconPath);

                Directory.CreateDirectory(_iconDirectory);
                if (!File.Exists(iconPath)) File.WriteAllBytes(iconPath, png);
                if (current is not null && current.SequenceEqual(lines)) return;

                WriteEntry(lines);
                foreach (var stale in Directory.GetFiles(_iconDirectory, "*.png").Where(p => p != iconPath))
                    File.Delete(stale);
                _refresh();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogService.Warning("No se pudo cambiar el icono de la entrada de escritorio", ex);
            }
        }
    }

    /// <summary>Deshace <see cref="Apply"/>. Una entrada que Enki no haya tocado se deja como está.</summary>
    public void Restore()
    {
        lock (_gate)
        {
            try
            {
                if (File.Exists(_userEntry))
                {
                    var lines = File.ReadAllLines(_userEntry).ToList();
                    if (GetValue(lines, OverrideKey) is not null)
                    {
                        File.Delete(_userEntry);
                        _refresh();
                    }
                    else if (GetValue(lines, OriginalIconKey) is { } original)
                    {
                        SetValue(lines, IconKey, original);
                        lines.RemoveAll(l => IsKey(l, OriginalIconKey));
                        WriteEntry(lines);
                        _refresh();
                    }
                }
                if (Directory.Exists(_iconDirectory)) Directory.Delete(_iconDirectory, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogService.Warning("No se pudo restaurar el icono de la entrada de escritorio", ex);
            }
        }
    }

    private void WriteEntry(List<string> lines)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_userEntry)!);
        var temporary = _userEntry + ".tmp";
        File.WriteAllText(temporary, string.Join('\n', lines) + "\n");
        File.Move(temporary, _userEntry, overwrite: true);
    }

    private static bool IsKey(string line, string key) =>
        line.StartsWith(key, StringComparison.Ordinal) && line[key.Length..].TrimStart().StartsWith('=');

    /// <summary>Tramo de líneas del grupo principal: las acciones (<c>[Desktop Action …]</c>) tienen su
    /// propio <c>Icon=</c>, que no hay que tocar.</summary>
    private static (int Start, int End) MainGroup(List<string> lines)
    {
        var start = lines.IndexOf(GroupHeader) + 1;
        if (start == 0) return (0, 0);
        var end = lines.FindIndex(start, l => l.StartsWith('['));
        return (start, end < 0 ? lines.Count : end);
    }

    private static int FindKey(List<string> lines, string key)
    {
        var (start, end) = MainGroup(lines);
        return lines.FindIndex(start, end - start, l => IsKey(l, key));
    }

    private static string? GetValue(List<string> lines, string key)
    {
        var index = FindKey(lines, key);
        return index < 0 ? null : lines[index][(lines[index].IndexOf('=') + 1)..].Trim();
    }

    private static void SetValue(List<string> lines, string key, string value)
    {
        var index = FindKey(lines, key);
        if (index >= 0) lines[index] = $"{key}={value}";
        else lines.Insert(MainGroup(lines).Start, $"{key}={value}");
    }

    /// <summary>Avisa al escritorio de que la entrada cambió. Las herramientas que falten se saltan.</summary>
    private static void RefreshDesktop(string applicationsDirectory)
    {
        Run("update-desktop-database", applicationsDirectory);
        if (!Run("kbuildsycoca6")) Run("kbuildsycoca5");
    }

    private static bool Run(string tool, params string[] arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(tool, arguments)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            if (process is null) return false;
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.WaitForExit(15_000);
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}
