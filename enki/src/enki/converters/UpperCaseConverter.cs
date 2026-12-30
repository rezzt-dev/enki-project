using System;
using System.Globalization;
using Avalonia.Data.Converters;
using enki.Services;

namespace enki.Converters;

/// <summary>Mayúsculas de la interfaz predeterminada. La mejorada escribe en frase, así que ahí devuelve el
/// texto tal cual; sus micro-rótulos usan <see cref="MicroLabelConverter"/>.</summary>
public sealed class UpperCaseConverter : IValueConverter
{
    public static readonly UpperCaseConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && InterfaceDesignService.Current == InterfaceDesign.Default ? s.ToUpper(culture) : value;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
