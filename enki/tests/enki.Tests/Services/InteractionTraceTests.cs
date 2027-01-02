using Avalonia.Input;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

public class InteractionTraceTests
{
    [Fact]
    public void Trace_IsOffByDefault_AndMeasureDoesNothing()
    {
        Assert.False(InteractionTrace.Enabled);
        Assert.Equal(default, InteractionTrace.Measure("tramo", "detalle"));
    }

    [Theory]
    [InlineData(Key.A, KeyModifiers.None)]
    [InlineData(Key.D7, KeyModifiers.Shift)]
    public void Describe_NeverNamesTheTypedKey(Key key, KeyModifiers modifiers) =>
        Assert.Equal("tecla", InteractionTrace.Describe(key, modifiers));

    [Fact]
    public void Describe_NamesShortcuts() =>
        Assert.Equal("Control,Shift+F", InteractionTrace.Describe(Key.F, KeyModifiers.Control | KeyModifiers.Shift));

    [Theory]
    [InlineData(Key.LeftCtrl, true)]
    [InlineData(Key.RightShift, true)]
    [InlineData(Key.D2, false)]
    public void IsModifier_SkipsHalfPressedShortcuts(Key key, bool expected) =>
        Assert.Equal(expected, InteractionTrace.IsModifier(key));
}
