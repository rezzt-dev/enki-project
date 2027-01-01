using System;
using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using enki.Localization;

namespace enki.Services;

/// <summary>Diseño de la interfaz. Es independiente del tema, la paleta y la forma de las esquinas.</summary>
public enum InterfaceDesign
{
    /// <summary>La interfaz de siempre. Valor predeterminado.</summary>
    Default,
    /// <summary>La interfaz nueva, completa y en pruebas: <c>styles/Enhanced.axaml</c>.</summary>
    Enhanced,
}

/// <summary>Activa o retira la interfaz mejorada sin reiniciar. En modo <see cref="InterfaceDesign.Default"/>
/// no se carga nada de ella, así que la interfaz de siempre no cambia.
/// <para>Para cambiar la interfaz nueva: los tokens van en <c>styles/enhanced/Tokens.axaml</c>, los estilos en
/// <c>styles/Enhanced.axaml</c> y las pantallas con otra composición en <c>views/enhanced/</c>, registradas en
/// <c>views/DesignViews.cs</c>.</para></summary>
public static class InterfaceDesignService
{
    private static readonly Uri BaseUri = new("avares://enki/");
    private static StyleInclude? _enhancedStyles;
    private static ResourceInclude? _enhancedTokens;

    public static InterfaceDesign Current { get; private set; } = InterfaceDesign.Default;

    /// <summary>Se dispara cuando cambia el diseño activo, con sus recursos y estilos ya puestos o retirados.</summary>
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
            // Primero los tokens: los estilos y las vistas que se creen después ya los encuentran.
            var dictionaries = app.Resources.MergedDictionaries;
            if (design == InterfaceDesign.Enhanced)
            {
                _enhancedTokens ??= new ResourceInclude(BaseUri) { Source = new Uri(BaseUri, "styles/enhanced/Tokens.axaml") };
                // Al final de las dos listas para que ganen a los de la interfaz predeterminada.
                if (!dictionaries.Contains(_enhancedTokens)) dictionaries.Add(_enhancedTokens);
                _enhancedStyles ??= new StyleInclude(BaseUri) { Source = new Uri(BaseUri, "styles/Enhanced.axaml") };
                if (!app.Styles.Contains(_enhancedStyles)) app.Styles.Add(_enhancedStyles);
            }
            else
            {
                if (_enhancedStyles is not null) app.Styles.Remove(_enhancedStyles);
                if (_enhancedTokens is not null) dictionaries.Remove(_enhancedTokens);
            }
        }
        if (!changed) return;
        // Los conversores de mayúsculas dependen del diseño: se vuelven a evaluar los textos ya enlazados.
        LocalizationService.Instance.RefreshBindings();
        Changed?.Invoke();
    }
}
