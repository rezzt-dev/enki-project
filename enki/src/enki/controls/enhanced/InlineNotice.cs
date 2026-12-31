using Avalonia;
using Avalonia.Controls;
using Material.Icons;

namespace enki.Controls;

/// <summary>Aviso en línea: icono, una frase, un detalle que se despliega y, como contenido, una
/// acción.</summary>
public sealed class InlineNotice : ContentControl
{
    public static readonly StyledProperty<StatusKind> KindProperty =
        AvaloniaProperty.Register<InlineNotice, StatusKind>(nameof(Kind), StatusKind.Warning);

    public static readonly StyledProperty<string?> MessageProperty =
        AvaloniaProperty.Register<InlineNotice, string?>(nameof(Message));

    public static readonly StyledProperty<string?> DetailProperty =
        AvaloniaProperty.Register<InlineNotice, string?>(nameof(Detail));

    public StatusKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public string? Message
    {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public string? Detail
    {
        get => GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }
}
