using System;
using System.Collections.Generic;
using Avalonia.Controls;
using enki.Services;

namespace enki.Views;

/// <summary>Único punto que elige qué vista se construye según el diseño activo, para que las vistas no lleven
/// condicionales de diseño. La predeterminada es la de siempre; la mejorada declara aquí sus variantes propias
/// (<c>views/enhanced/</c>), que usan los mismos ViewModels.</summary>
public static class DesignViews
{
    /// <summary>Variantes de la mejorada. La clave es lo que sustituyen: el ViewModel de una sección (la busca
    /// <see cref="SectionHost"/>) o el tipo de la vista predeterminada que se crea desde código.</summary>
    internal static readonly Dictionary<Type, Func<Control>> Enhanced = [];

    /// <summary>Crea la variante mejorada de <paramref name="key"/>; <c>null</c> si el diseño activo es el
    /// predeterminado o esa pantalla todavía no tiene la suya.</summary>
    public static Control? CreateEnhanced(Type key) =>
        InterfaceDesignService.Current == InterfaceDesign.Enhanced && Enhanced.TryGetValue(key, out var create)
            ? create()
            : null;
}
