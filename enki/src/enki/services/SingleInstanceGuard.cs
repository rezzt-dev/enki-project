using System;
using System.Threading;

namespace enki.Services;

/// <summary>Detects whether this process is the first Enki instance for the current user.
/// The Mutex is kept alive for the process lifetime (held in a static field) so later
/// launches see it as still owned; it is released automatically when the process exits.
///
/// <para>Solo decide quién atiende la línea de comandos y el atajo global. Que un vault no se abra en dos
/// instancias lo garantiza <see cref="VaultInstanceLock"/>.</para></summary>
public static class SingleInstanceGuard
{
    private const string MutexName = "Enki-SingleInstance-Guard";

    private static Mutex? _mutex;

    public static bool IsFirstInstance { get; private set; }

    public static void Acquire()
    {
        // Con el nombre del usuario: fuera de Windows el mutex lo comparten todos los del equipo.
        IsFirstInstance = TryAcquire(SystemMutexName.For($"{MutexName}-{Environment.UserName}"), out var mutex);
        // Sin soltarlo, una segunda instancia lo mantendría vivo tras cerrarse la primera, y la siguiente
        // que se abriese tampoco se tendría por primera.
        if (IsFirstInstance) _mutex = mutex;
        else mutex.Dispose();
    }

    /// <summary>Underlying mechanism behind <see cref="Acquire"/>, exposed with an explicit mutex name so
    /// tests can exercise "first instance wins, second instance detects it" without touching the real
    /// process-wide <see cref="MutexName"/> (which <see cref="Acquire"/> can only meaningfully claim once
    /// per process) — see <c>SingleInstanceGuardTests</c>. Returns <see langword="true"/> only when this
    /// call is the one that created the named system mutex; the caller owns disposing the returned
    /// <see cref="Mutex"/> once it's done "holding" the slot.</summary>
    internal static bool TryAcquire(string mutexName, out Mutex mutex)
    {
        mutex = new Mutex(initiallyOwned: true, mutexName, out var createdNew);
        return createdNew;
    }
}

/// <summary>Nombre de un mutex visible para todas las instancias del usuario. Fuera de Windows, .NET guarda
/// los mutex sin prefijo por sesión de terminal: uno creado desde el lanzador del escritorio no lo ve un Enki
/// abierto desde una consola. En Windows la sesión es la del usuario, que es justo lo que se quiere.</summary>
internal static class SystemMutexName
{
    public static string For(string name) => OperatingSystem.IsWindows() ? name : @"Global\" + name;
}
