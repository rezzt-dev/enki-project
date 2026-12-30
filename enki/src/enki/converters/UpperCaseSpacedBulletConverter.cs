using System;
using System.Globalization;
using System.Text.RegularExpressions;
using enki.Services;
using Avalonia.Data.Converters;

namespace enki.Converters;

// Igual que UpperCaseConverter, pero además abre hueco alrededor de los separadores "•" que
// puede traer el propio nombre (p.ej. "Main • To do list"). page-title usa LetterSpacing="-1"
// para titulares grandes y compactos, y ese ajuste negativo se aplica también al espacio pegado
// al "•", así que a simple vista el separador queda encajado contra las palabras vecinas.
// La interfaz mejorada escribe los titulares en frase: ahí solo abre el hueco.
public sealed class UpperCaseSpacedBulletConverter : IValueConverter
{
    public static readonly UpperCaseSpacedBulletConverter Instance = new();

    private static readonly Regex BulletWithSpacing = new(@"\s*•\s*", RegexOptions.Compiled, RegexSafety.MatchTimeout);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s
            ? BulletWithSpacing.Replace(InterfaceDesignService.Current == InterfaceDesign.Default ? s.ToUpper(culture) : s, "   •   ")
            : value;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
