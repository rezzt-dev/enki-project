using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace enki.Converters;

/// <summary>Micro-rótulo: en mayúsculas en los dos diseños. En la interfaz mejorada es la única excepción a la
/// escritura en frase, y como mucho hay uno por zona.</summary>
public sealed class MicroLabelConverter : IValueConverter
{
    public static readonly MicroLabelConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s ? s.ToUpper(culture) : value;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
