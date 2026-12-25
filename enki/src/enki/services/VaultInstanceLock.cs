using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace enki.Services;

/// <summary>Garantiza que un vault solo esté abierto en una instancia de Enki. Puede haber varias
/// instancias a la vez, pero cada una con su propio vault: dos procesos escribiendo las mismas notas,
/// tableros y ajustes se pisarían entre sí.
///
/// <para>El bloqueo es un archivo abierto en exclusiva durante todo el tiempo que el vault está abierto. No
/// es un <see cref="Mutex"/> porque hay que soltarlo al cambiar de vault desde cualquier hilo, y porque el
/// sistema lo libera solo si el proceso muere: un cierre inesperado nunca deja el vault inaccesible. Lo que
/// cuenta es el bloqueo, no la existencia del archivo, que se queda en disco.</para>
///
/// <para>Los archivos viven en los datos locales del usuario y no dentro del vault: ahí los copiarían
/// Syncthing o Dropbox, y la copia de seguridad se toparía con un archivo que no puede leer. Tampoco usan
/// <see cref="AppDataDirectory"/>, para que un build de desarrollo y la aplicación instalada se
/// vean entre sí. El límite es este equipo y este usuario.</para></summary>
public sealed class VaultInstanceLock : IDisposable
{
    private const int MaxLinkDepth = 16;
    private const int ClaimAttempts = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

    private readonly string _directory;
    private readonly object _gate = new();
    private FileStream? _held;
    private string? _heldFile;

    /// <param name="directory">Carpeta de los archivos de bloqueo; los tests pasan una desechable.</param>
    public VaultInstanceLock(string? directory = null) =>
        _directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
            "Enki", "vault-locks");

    /// <summary>Reserva <paramref name="vaultPath"/> para esta instancia y suelta el vault que tuviera antes.
    /// Devuelve <see langword="false"/>, conservando el anterior, si lo tiene abierto otra instancia.</summary>
    public bool TryClaim(string vaultPath)
    {
        var file = LockFileFor(vaultPath);
        lock (_gate)
        {
            if (_held is not null && file == _heldFile) return true;

            // Reintento corto: la otra instancia puede estar terminando de cerrarse o solo comprobando.
            FileStream? claimed = null;
            for (var attempt = 1; (claimed = TryOpen(file)) is null && attempt < ClaimAttempts; attempt++)
                Thread.Sleep(RetryDelay);
            if (claimed is null) return false;

            _held?.Dispose();
            _held = claimed;
            _heldFile = file;
            return true;
        }
    }

    /// <summary>Si esta instancia tiene reservado <paramref name="vaultPath"/>.</summary>
    public bool Holds(string vaultPath)
    {
        var file = LockFileFor(vaultPath);
        lock (_gate) return _held is not null && file == _heldFile;
    }

    /// <summary>Si <paramref name="vaultPath"/> está abierto ahora mismo en otra instancia. Solo sirve para
    /// informar: quien vaya a abrirlo tiene que pasar por <see cref="TryClaim"/>.</summary>
    public bool IsHeldElsewhere(string vaultPath)
    {
        if (Holds(vaultPath)) return false;
        var file = LockFileFor(vaultPath);
        if (!File.Exists(file)) return false;
        using var probe = TryOpen(file);
        return probe is null;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _held?.Dispose();
            _held = null;
            _heldFile = null;
        }
    }

    private FileStream? TryOpen(string file)
    {
        Directory.CreateDirectory(_directory);
        try
        {
            return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex) when (IsSharingViolation(ex))
        {
            return null;
        }
    }

    /// <summary>ERROR_SHARING_VIOLATION o ERROR_LOCK_VIOLATION en Windows; en Linux y macOS .NET conserva
    /// EWOULDBLOCK (11 y 35) como HResult. Cualquier otro fallo no significa «en uso» y se propaga.</summary>
    private static bool IsSharingViolation(IOException ex) => OperatingSystem.IsWindows()
        ? (ex.HResult & 0xFFFF) is 0x20 or 0x21
        : ex.HResult is 11 or 35;

    private string LockFileFor(string vaultPath)
    {
        var identity = ResolveLinks(vaultPath, 0);
        if (VaultService.PathComparison == StringComparison.OrdinalIgnoreCase) identity = identity.ToUpperInvariant();
        return Path.Combine(_directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))) + ".lock");
    }

    /// <summary>Ruta real, con los enlaces simbólicos de todos sus tramos resueltos: el mismo vault abierto
    /// a través de un enlace sigue siendo el mismo vault.</summary>
    private static string ResolveLinks(string path, int depth)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var current = Path.GetPathRoot(full)!;
        foreach (var part in full[current.Length..].Split(
                     [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            if (depth < MaxLinkDepth && LinkTarget(current) is { } target) current = ResolveLinks(target, depth + 1);
        }
        return current;
    }

    private static string? LinkTarget(string path)
    {
        try
        {
            return new DirectoryInfo(path).ResolveLinkTarget(returnFinalTarget: true)?.FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>El vault ya está abierto en otra instancia de Enki (ver <see cref="VaultInstanceLock"/>). Deriva
/// de <see cref="IOException"/> por el mismo motivo que <see cref="VaultUnavailableException"/>.</summary>
public sealed class VaultInUseException(string vaultPath)
    : IOException($"El vault '{vaultPath}' ya está abierto en otra instancia de Enki.");
