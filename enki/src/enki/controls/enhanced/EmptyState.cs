using Avalonia;
using Avalonia.Controls;

namespace enki.Controls;

/// <summary>Estado vacío: qué irá ahí y, como contenido, la acción para empezar. Sin recuadro ni icono.</summary>
public class EmptyState : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<EmptyState, string?>(nameof(Title));

    public static readonly StyledProperty<string?> DescriptionProperty =
        AvaloniaProperty.Register<EmptyState, string?>(nameof(Description));

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }
}

/// <summary>Error de una zona entera: qué pasó, por qué si se sabe, qué hacer y, aparte y plegado, el detalle
/// técnico.</summary>
public sealed class ErrorState : EmptyState
{
    public static readonly StyledProperty<string?> DetailProperty =
        AvaloniaProperty.Register<ErrorState, string?>(nameof(Detail));

    public string? Detail
    {
        get => GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }
}
