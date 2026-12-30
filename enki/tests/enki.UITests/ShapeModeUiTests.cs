using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Threading;
using Avalonia.VisualTree;
using enki.Services;
using Xunit;

namespace enki.UITests;

/// <summary>Forma de la interfaz (Cuadrada / Redondeada): el cambio de <see cref="ShapeService"/> llega en
/// caliente a controles ya abiertos mediante los tokens <c>DynamicResource</c> de <c>styles/Shape.axaml</c>,
/// el modo Cuadrado conserva los radios en cero, y los lados que se tocan en un grupo segmentado quedan
/// rectos. Cada prueba devuelve la aplicación al modo Cuadrado: el recurso es global al proceso.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public class ShapeModeUiTests : IDisposable
{
    public ShapeModeUiTests()
    {
        HeadlessApp.EnsureInitialized();
        Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        ShapeService.Apply(CornerStyle.Square);
    }

    public void Dispose() => ShapeService.Apply(CornerStyle.Square);

    private static Window Show(Control content)
    {
        var window = new Window { Content = content, Width = 600, Height = 300 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static CornerRadius PresenterRadius(Control control) =>
        control.GetVisualDescendants().OfType<ContentPresenter>().First().CornerRadius;

    [Fact]
    public void SquareMode_KeepsEveryClassOfControlSharp()
    {
        var pill = new Button { Content = "A" };
        pill.Classes.Add("pill");
        var field = new TextBox();
        var card = new Border();
        card.Classes.Add("card");
        var window = Show(new StackPanel { Children = { pill, field, card } });
        try
        {
            Assert.Equal(new CornerRadius(0), PresenterRadius(pill));
            Assert.Equal(new CornerRadius(0), field.CornerRadius);
            Assert.Equal(new CornerRadius(0), card.CornerRadius);
        }
        finally { window.Close(); }
    }

    [Fact]
    public void SwitchingToRounded_UpdatesAlreadyOpenControls_WithoutCapsules()
    {
        var pill = new Button { Content = "A" };
        pill.Classes.Add("pill");
        var compact = new Button { Content = "A" };
        compact.Classes.Add("pill");
        compact.Classes.Add("pill-compact");
        var field = new TextBox();
        var card = new Border();
        card.Classes.Add("card");
        var modal = new Border();
        modal.Classes.Add("modal-card");
        var window = Show(new StackPanel { Children = { pill, compact, field, card, modal } });
        try
        {
            ShapeService.Apply(CornerStyle.Rounded);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(new CornerRadius(8), PresenterRadius(pill));
            Assert.Equal(new CornerRadius(8), field.CornerRadius);
            Assert.Equal(new CornerRadius(8), card.CornerRadius);
            Assert.Equal(new CornerRadius(12), modal.CornerRadius);

            // Ningún botón es una cápsula: el radio queda por debajo de la mitad de la altura.
            foreach (var button in new[] { pill, compact })
                Assert.True(PresenterRadius(button).TopLeft * 2 < button.Bounds.Height,
                    $"El botón de {button.Bounds.Height}px sería una cápsula");

            ShapeService.Apply(CornerStyle.Square);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new CornerRadius(0), PresenterRadius(pill));
            Assert.Equal(new CornerRadius(0), card.CornerRadius);
        }
        finally { window.Close(); }
    }

    [Fact]
    public void SegmentedGroup_RoundsOnlyTheOuterEnds_InRoundedMode()
    {
        var left = new RadioButton { Content = "A", GroupName = "g" };
        var middle = new RadioButton { Content = "B", GroupName = "g" };
        var right = new RadioButton { Content = "C", GroupName = "g" };
        foreach (var segment in new[] { left, middle, right }) segment.Classes.Add("segment");
        var window = Show(new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { left, middle, right } });
        try
        {
            ShapeService.Apply(CornerStyle.Rounded);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(new CornerRadius(8, 0, 0, 8), left.CornerRadius);
            Assert.Equal(new CornerRadius(0), middle.CornerRadius);
            Assert.Equal(new CornerRadius(0, 8, 8, 0), right.CornerRadius);
        }
        finally { window.Close(); }
    }

    [Fact]
    public void NavItem_ActiveKeepsItsAccentEdgeStraight_InRoundedMode()
    {
        var item = new Button { Content = "A" };
        item.Classes.Add("nav-item");
        item.Classes.Add("active");
        var window = Show(item);
        try
        {
            ShapeService.Apply(CornerStyle.Rounded);
            Dispatcher.UIThread.RunJobs();

            var radius = PresenterRadius(item);
            Assert.Equal(0, radius.TopLeft);
            Assert.Equal(0, radius.BottomLeft);
            Assert.Equal(8, radius.TopRight);
            Assert.Equal(8, radius.BottomRight);
        }
        finally { window.Close(); }
    }
}
