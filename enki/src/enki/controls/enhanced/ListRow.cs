using Avalonia;
using Avalonia.Controls;

namespace enki.Controls;

/// <summary>Fila de lista: margen de 64 (fecha u hora), contenido y metadatos a la derecha. Si se
/// puede pulsar, va dentro de un <c>Button.list-row</c>.</summary>
public sealed class ListRow : ContentControl
{
    public static readonly StyledProperty<string?> GutterProperty =
        AvaloniaProperty.Register<ListRow, string?>(nameof(Gutter));

    public static readonly StyledProperty<object?> MetaProperty =
        AvaloniaProperty.Register<ListRow, object?>(nameof(Meta));

    public string? Gutter
    {
        get => GetValue(GutterProperty);
        set => SetValue(GutterProperty, value);
    }

    public object? Meta
    {
        get => GetValue(MetaProperty);
        set => SetValue(MetaProperty, value);
    }
}
