using System;
using System.Collections.Generic;
using System.IO;

namespace enki.UITests;

/// <summary>Apunta <c>HOME</c>, las carpetas XDG y <c>PATH</c> a directorios temporales mientras vive. Las capturas y las
/// medidas montan la aplicación entera, y parte de ella (la personalidad y el historial del asistente, las
/// habilidades instaladas) cuelga de la carpeta del usuario y no de la de ajustes, y busca los CLI de IA en el
/// <c>PATH</c>: sin esto, las imágenes enseñarían datos y rutas reales del equipo. Solo aísla en Linux y macOS; en Windows esas rutas no salen del
/// entorno.</summary>
internal sealed class IsolatedUserProfile : IDisposable
{
    private readonly Dictionary<string, string?> _previous = [];

    public IsolatedUserProfile(string directory)
    {
        foreach (var (name, relative) in new[]
                 {
                     ("HOME", ""), ("XDG_CONFIG_HOME", ".config"), ("XDG_DATA_HOME", ".local/share"),
                     ("XDG_CACHE_HOME", ".cache"), ("PATH", "bin")
                 })
        {
            var path = Path.Combine(directory, "home", relative);
            Directory.CreateDirectory(path);
            _previous[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, path);
        }
    }

    public void Dispose()
    {
        foreach (var (name, value) in _previous) Environment.SetEnvironmentVariable(name, value);
    }
}
