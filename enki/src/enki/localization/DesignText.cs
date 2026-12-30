using System.Globalization;
using enki.Services;

namespace enki.Localization;

/// <summary>Mayúsculas de los textos que se componen en código (días, meses, etiquetas): la interfaz
/// predeterminada los escribe en mayúsculas y la mejorada en frase. Los textos de los recursos tienen su
/// variante <c>_Sentence</c>, que resuelve <see cref="LocalizationService"/>.</summary>
public static class DesignText
{
    /// <summary>Verdadero en la interfaz predeterminada.</summary>
    public static bool Caps => InterfaceDesignService.Current == InterfaceDesign.Default;

    /// <summary>Palabra dentro de una frase: en la mejorada se respeta como la escribe el idioma.</summary>
    public static string Word(string value, CultureInfo culture) => Caps ? value.ToUpper(culture) : value;

    /// <summary>Rótulo suelto: en la mejorada empieza por mayúscula.</summary>
    public static string Label(string value, CultureInfo culture) => Caps ? value.ToUpper(culture) : Capitalize(value, culture);

    /// <summary>Nombre corto de un día. Algunos idiomas ya lo dan en mayúsculas («LU» en español), así que la
    /// mejorada también baja el resto.</summary>
    public static string Day(string value, CultureInfo culture) =>
        Caps ? value.ToUpper(culture) : Capitalize(value.ToLower(culture), culture);

    /// <summary>Frase ya compuesta con <see cref="Word"/>: la mejorada solo pone la primera mayúscula.</summary>
    public static string Sentence(string value, CultureInfo culture) => Caps ? value : Capitalize(value, culture);

    private static string Capitalize(string value, CultureInfo culture) =>
        value.Length == 0 ? value : char.ToUpper(value[0], culture) + value[1..];
}
