using System;
using Avalonia;
using Avalonia.Markup.Xaml.Styling;

namespace enki.Services;

/// <summary>Diseño de la interfaz. Es independiente del tema, la paleta y la forma de las esquinas.</summary>
public enum InterfaceDesign
{
    /// <summary>La interfaz de siempre. Valor predeterminado.</summary>
    Default,
    /// <summary>La interfaz nueva, en desarrollo: <c>styles/Enhanced.axaml</c>.</summary>
    Enhanced,
}

/// <summary>Activa o retira la interfaz mejorada sin reiniciar. En modo <see cref="InterfaceDesign.Default"/>
/// no se carga nada de ella, así que la interfaz de siempre no cambia.
/// <para>Para desarrollar la interfaz nueva: los estilos van en <c>styles/Enhanced.axaml</c>; las vistas que
/// necesiten otra disposición consultan <see cref="Current"/> y se suscriben a <see cref="Changed"/>.</para></summary>
public static class InterfaceDesignService
{
    private static readonly Uri BaseUri = new("avares://enki/");
    private static StyleInclude? _enhancedStyles;

    public static InterfaceDesign Current { get; private set; } = InterfaceDesign.Default;

    /// <summary>Se dispara cuando cambia el diseño activo.</summary>
    public static event Action? Changed;

    /// <summary>Interpreta el valor guardado en los ajustes; cualquier valor desconocido vuelve al predeterminado.</summary>
    public static InterfaceDesign Parse(string? value) =>
        Enum.TryParse<InterfaceDesign>(value, ignoreCase: true, out var design) && Enum.IsDefined(design)
            ? design
            : InterfaceDesign.Default;

    public static void Apply(InterfaceDesign design)
    {
        var changed = Current != design;
        Current = design;
        if (Application.Current is { } app)
        {
            if (design == InterfaceDesign.Enhanced)
            {
                _enhancedStyles ??= new StyleInclude(BaseUri) { Source = new Uri(BaseUri, "styles/Enhanced.axaml") };
                // Al final de la lista para que sus estilos ganen a los de la interfaz predeterminada.
                if (!app.Styles.Contains(_enhancedStyles)) app.Styles.Add(_enhancedStyles);
            }
            else if (_enhancedStyles is not null) app.Styles.Remove(_enhancedStyles);
        }
        if (changed) Changed?.Invoke();
    }
}
