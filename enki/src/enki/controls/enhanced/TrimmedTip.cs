using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace enki.Controls;

/// <summary>Ayuda emergente que repite el propio texto: con <c>OnlyWhenTrimmed</c> solo se abre si el
/// <see cref="TextBlock"/> está recortado, porque si se lee entero no añade nada.</summary>
public static class TrimmedTip
{
    public static readonly AttachedProperty<bool> OnlyWhenTrimmedProperty =
        AvaloniaProperty.RegisterAttached<TextBlock, bool>("OnlyWhenTrimmed", typeof(TrimmedTip));

    static TrimmedTip()
    {
        OnlyWhenTrimmedProperty.Changed.AddClassHandler<TextBlock>((text, change) =>
        {
            ToolTip.RemoveToolTipOpeningHandler(text, OnOpening);
            if (change.GetNewValue<bool>()) ToolTip.AddToolTipOpeningHandler(text, OnOpening);
        });
    }

    public static bool GetOnlyWhenTrimmed(TextBlock text) => text.GetValue(OnlyWhenTrimmedProperty);

    public static void SetOnlyWhenTrimmed(TextBlock text, bool value) => text.SetValue(OnlyWhenTrimmedProperty, value);

    public static bool IsTrimmed(TextBlock text) => text.TextLayout.TextLines.Any(line => line.HasCollapsed);

    private static void OnOpening(object? sender, CancelRoutedEventArgs e)
    {
        if (sender is TextBlock text && !IsTrimmed(text)) e.Cancel = true;
    }
}
