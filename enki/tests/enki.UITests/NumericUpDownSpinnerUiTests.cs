using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace enki.UITests;

/// <summary>El NumericUpDown usa el spinner propio (<c>EnkiButtonSpinner</c>): chevrons apilados en una
/// columna estrecha, con un hover plano en lugar del bloque gris de los botones Fluent. Los tests fijan que
/// el tema se aplica de verdad, que los botones siguen funcionando y que el límite los desactiva.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public class NumericUpDownSpinnerUiTests
{
    public NumericUpDownSpinnerUiTests()
    {
        HeadlessApp.EnsureInitialized();
        Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
    }

    private static (NumericUpDown Control, RepeatButton Up, RepeatButton Down) Realize(decimal value, decimal max = 12)
    {
        var control = new NumericUpDown { Minimum = 1, Maximum = max, Increment = 1, Value = value, Width = 110, ShowButtonSpinner = true };
        var window = new Window { Content = control, Width = 300, Height = 120 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var buttons = control.GetVisualDescendants().OfType<RepeatButton>().ToList();
        return (control,
            buttons.Single(b => b.Name == "PART_IncreaseButton"),
            buttons.Single(b => b.Name == "PART_DecreaseButton"));
    }

    [Fact]
    public void Spinner_uses_enki_theme_with_stacked_buttons()
    {
        var (control, up, down) = Realize(6);

        var spinner = control.GetVisualDescendants().OfType<ButtonSpinner>().Single();
        Assert.Same(Application.Current!.FindResource("EnkiButtonSpinner"), spinner.Theme);
        Assert.Equal(0, Grid.GetRow(up));
        Assert.Equal(1, Grid.GetRow(down));
    }

    [Fact]
    public void Buttons_change_value_and_disable_at_limit()
    {
        var (control, up, down) = Realize(11);

        up.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(12, control.Value);
        Assert.False(up.IsEffectivelyEnabled);
        Assert.True(down.IsEffectivelyEnabled);
    }

    [Fact]
    public void Hover_background_is_flat_ink_tint()
    {
        var (_, up, _) = Realize(6);
        up.Transitions = null;
        ((IPseudoClasses)up.Classes).Set(":pointerover", true);

        var expected = up.FindResource(Application.Current!.ActualThemeVariant, "Ink05");
        Assert.Equal((expected as ISolidColorBrush)?.Color ?? (expected as Color?),
            (up.Background as ISolidColorBrush)?.Color);
    }
}
