using enki.Services;

namespace enki.ViewModels;

/// <summary>Vista previa de un widget desde Ajustes › Inicio: la ventana emergente pinta la sección real
/// (misma plantilla de <see cref="Views.DashboardView"/>, mismos datos del vault) aunque todavía no esté en
/// el panel. Los widgets solo calculan sus datos si están a la vista (<see cref="IsKeyShown"/>), así que
/// mientras dura la vista previa su clave cuenta como visible para la carga — nunca para
/// <see cref="RebuildSections"/>, de modo que el panel real no cambia por mirar un widget.</summary>
public sealed partial class DashboardViewModel
{
    /// <summary>Clave del widget que se está previsualizando, o <see langword="null"/>.</summary>
    private string? _previewKey;

    /// <summary>Crea la sección <paramref name="key"/> lista para pintarse sola, con la geometría por
    /// defecto de una ficha nueva (<see cref="DashboardLayoutEngine.DefaultSpanFor"/> sobre la rejilla de
    /// <see cref="DashboardLayoutEngine.DefaultColumns"/> columnas, una fila), y recarga los datos si el
    /// widget no estaba ya a la vista. Devuelve <see langword="null"/> si la clave no existe.</summary>
    public DashboardSectionViewModel? BeginWidgetPreview(string key)
    {
        if (!SectionFactories.TryGetValue(key, out var factory)) return null;

        var wasLoaded = IsKeyShown(key);
        _previewKey = key;
        if (!wasLoaded && IsKeyShown(key)) Reload();

        var section = factory();
        section.GridRow = 0;
        section.GridColumn = 0;
        section.GridRowSpan = 1;
        section.GridColumnSpan = DashboardLayoutEngine.DefaultSpanFor(key, DashboardLayoutEngine.DefaultColumns);
        return section;
    }

    /// <summary>Termina la vista previa. No recarga: los datos de más que se hayan leído no se pintan en
    /// el panel, y la siguiente visita al Dashboard vuelve a calcular solo lo que está a la vista.</summary>
    public void EndWidgetPreview() => _previewKey = null;

    /// <summary>Si el módulo del que depende <paramref name="key"/> está activo. Un widget de un módulo
    /// desactivado no aparece en el panel aunque se active en Ajustes.</summary>
    public bool IsWidgetAvailable(string key) => IsSectionAvailable(key);
}
