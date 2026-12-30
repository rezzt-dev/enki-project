using System.Threading.Tasks;

namespace enki.Services;

/// <summary>Adelanta la lectura de los ajustes a un hilo de trabajo mientras el hilo de interfaz levanta la
/// plataforma gráfica y los estilos.
///
/// <para>Sigue habiendo una sola instancia de <see cref="SettingsService"/> por proceso: su constructor puede
/// migrar el vault, guardar y abrir el llavero, así que no se puede repetir. Aquí solo cambia en qué hilo y
/// en qué momento se construye.</para></summary>
internal static class StartupSettings
{
    private static Task<SettingsService>? _loading;

    /// <summary>Empieza a leer los ajustes. Se llama una vez, desde <c>Program.Main</c>.</summary>
    public static void BeginLoad() => _loading ??= Task.Run(static () => new SettingsService(null, null, new VaultInstanceLock()));

    /// <summary>Entrega los ajustes, esperando si todavía se están leyendo. Un fallo sale aquí con su
    /// excepción original, dentro del bloque que sabe enseñar la ventana de error de arranque. Sin carga previa
    /// (diseñador, tests) los lee en el momento.</summary>
    public static SettingsService Take()
    {
        var loading = _loading;
        _loading = null;
        return loading is null ? new SettingsService() : loading.GetAwaiter().GetResult();
    }
}
