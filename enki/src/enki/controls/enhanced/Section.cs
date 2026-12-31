using Avalonia;
using Avalonia.Controls.Primitives;

namespace enki.Controls;

/// <summary>Sección: título, explicación opcional y contenido, separada de la anterior por una línea. Es el
/// contenedor por defecto de la interfaz mejorada, en lugar de la tarjeta.</summary>
public sealed class Section : HeaderedContentControl
{
    public static readonly StyledProperty<string?> DescriptionProperty =
        AvaloniaProperty.Register<Section, string?>(nameof(Description));

    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }
}
