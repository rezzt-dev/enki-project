using System;
using Avalonia;
using Avalonia.Controls;

namespace enki.Views;

/// <summary>Hueco para una vista anidada en otra que tiene variante en la mejorada: construye la que toque al
/// diseño activo (ver <see cref="DesignViews"/>). No dibuja nada propio y la vista hereda su
/// <c>DataContext</c>. Al cambiar de diseño la shell se reconstruye y el hueco con ella.</summary>
public sealed class DesignSlot : Decorator
{
    public static readonly StyledProperty<Type?> ForProperty = AvaloniaProperty.Register<DesignSlot, Type?>(nameof(For));

    /// <summary>Tipo de la vista predeterminada.</summary>
    public Type? For { get => GetValue(ForProperty); set => SetValue(ForProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ForProperty || For is not { } type) return;
        Child = DesignViews.CreateEnhanced(type) ?? (Control)Activator.CreateInstance(type)!;
    }
}
