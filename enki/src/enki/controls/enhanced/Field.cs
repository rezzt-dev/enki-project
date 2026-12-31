using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace enki.Controls;

/// <summary>Campo de formulario: etiqueta visible encima, control, explicación y, debajo, el error con su
/// icono. El control toma la etiqueta como nombre de accesibilidad si no tiene otro.</summary>
public sealed class Field : HeaderedContentControl
{
    public static readonly StyledProperty<string?> DescriptionProperty =
        AvaloniaProperty.Register<Field, string?>(nameof(Description));

    public static readonly StyledProperty<string?> ErrorProperty =
        AvaloniaProperty.Register<Field, string?>(nameof(Error));

    private string? _givenName;

    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public string? Error
    {
        get => GetValue(ErrorProperty);
        set => SetValue(ErrorProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ErrorProperty) PseudoClasses.Set(":invalid", !string.IsNullOrEmpty(Error));
        if (change.Property == HeaderProperty || change.Property == ContentProperty) NameContent();
    }

    // Solo se pone o se cambia el nombre que puso este campo: el que traiga el control, manda.
    private void NameContent()
    {
        if (Content is not Control control || Header is not string label) return;
        var current = AutomationProperties.GetName(control);
        if (!string.IsNullOrEmpty(current) && current != _givenName) return;
        AutomationProperties.SetName(control, label);
        _givenName = label;
    }
}
