using Avalonia;
using Avalonia.Controls;

namespace enki.Views;

/// <summary>Las teclas de una paleta (ver <c>EnhancedPaletteKeys.axaml</c>).</summary>
public partial class EnhancedPaletteKeys : UserControl
{
    public static readonly StyledProperty<string?> ActionNameProperty =
        AvaloniaProperty.Register<EnhancedPaletteKeys, string?>(nameof(ActionName));

    public EnhancedPaletteKeys() => InitializeComponent();

    /// <summary>Lo que hace Intro en esta paleta.</summary>
    public string? ActionName
    {
        get => GetValue(ActionNameProperty);
        set => SetValue(ActionNameProperty, value);
    }
}
