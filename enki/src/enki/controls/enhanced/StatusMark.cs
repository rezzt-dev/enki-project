using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Material.Icons;

namespace enki.Controls;

/// <summary>Marca de estado única: forma, color y nombre. El nombre lo pone quien la usa y es obligatorio,
/// porque el estado no puede depender solo del color; con <see cref="ShowText"/> a falso queda en la ayuda y
/// en el nombre de accesibilidad.</summary>
public sealed class StatusMark : TemplatedControl
{
    public static readonly StyledProperty<StatusKind> KindProperty =
        AvaloniaProperty.Register<StatusMark, StatusKind>(nameof(Kind));

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<StatusMark, string?>(nameof(Text));

    public static readonly StyledProperty<bool> ShowTextProperty =
        AvaloniaProperty.Register<StatusMark, bool>(nameof(ShowText), true);

    public static readonly DirectProperty<StatusMark, MaterialIconKind> IconProperty =
        AvaloniaProperty.RegisterDirect<StatusMark, MaterialIconKind>(nameof(Icon), mark => mark.Icon);

    private MaterialIconKind _icon = IconFor(StatusKind.Neutral);

    public StatusMark() => Classify();

    public StatusKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool ShowText
    {
        get => GetValue(ShowTextProperty);
        set => SetValue(ShowTextProperty, value);
    }

    public MaterialIconKind Icon
    {
        get => _icon;
        private set => SetAndRaise(IconProperty, ref _icon, value);
    }

    public static MaterialIconKind IconFor(StatusKind kind) => kind switch
    {
        StatusKind.Active => MaterialIconKind.CircleHalfFull,
        StatusKind.Done => MaterialIconKind.CheckCircle,
        StatusKind.Warning => MaterialIconKind.Alert,
        StatusKind.Error => MaterialIconKind.CloseOctagon,
        _ => MaterialIconKind.CircleOutline,
    };

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == KindProperty) Classify();
        if (change.Property == TextProperty) AutomationProperties.SetName(this, Text ?? string.Empty);
        if (change.Property == TextProperty || change.Property == ShowTextProperty)
            ToolTip.SetTip(this, ShowText ? null : Text);
    }

    // La clase deja que los estilos pinten cada estado sin enlazar colores.
    private void Classify()
    {
        Icon = IconFor(Kind);
        foreach (var kind in System.Enum.GetValues<StatusKind>())
            PseudoClasses.Set($":{kind.ToString().ToLowerInvariant()}", kind == Kind);
    }
}
