using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using enki.Services;
using Xunit;

namespace enki.UITests;

/// <summary>Fluent pinta el fondo de un <see cref="TextBox"/> en la pieza de su plantilla al pasar el ratón,
/// enfocar o deshabilitar, por encima del fondo declarado: con el foco el campo se volvía negro o blanco puro.
/// Aquí se fija que el fondo es siempre el de la propia variante, y que la barra lateral no desplaza su
/// contenido al activar una sección.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public class InputChromeUiTests
{
    public InputChromeUiTests()
    {
        HeadlessApp.EnsureInitialized();
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
    }

    private static Color? ColorOf(IBrush? brush) => (brush as ISolidColorBrush)?.Color;

    [Theory]
    [InlineData("", ":focus")]
    [InlineData("", ":pointerover")]
    [InlineData("", ":disabled")]
    [InlineData("search", ":focus")]
    [InlineData("search", ":pointerover")]
    [InlineData("ghost", ":focus")]
    public void TextBox_KeepsItsOwnBackground_InEveryState(string classes, string state)
    {
        var box = new TextBox { Text = "texto" };
        if (classes.Length > 0) box.Classes.Add(classes);
        var window = new Window { Content = box, Width = 400, Height = 200 };
        window.Show();
        try
        {
            box.Transitions = null;
            var border = box.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_BorderElement");
            border.Transitions = null;
            var rest = ColorOf(box.Background);
            Assert.NotNull(rest);

            ((IPseudoClasses)box.Classes).Set(state, true);

            Assert.Equal(rest, ColorOf(border.Background));
        }
        finally { window.Close(); }
    }

    [Fact]
    public void NavItem_DoesNotShiftItsContent_WhenActivated()
    {
        var button = new Button { Content = "INICIO", Classes = { "nav-item" } };
        var window = new Window { Content = button, Width = 400, Height = 200 };
        window.Show();
        try
        {
            var rest = button.BorderThickness;
            button.Classes.Add("active");
            Assert.Equal(rest, button.BorderThickness);
        }
        finally { window.Close(); }
    }

    [Theory]
    [InlineData("Dark", "#141414", 4.4)]
    [InlineData("Light", "#EFEFEF", 3.0)]
    public void Placeholder_IsReadable_ButFainterThanMetadata(string variant, string field, double minimum)
    {
        Application.Current!.RequestedThemeVariant = variant == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        var box = new TextBox { PlaceholderText = "ejemplo", Classes = { "search" } };
        var window = new Window { Content = box, Width = 400, Height = 200 };
        window.Show();
        try
        {
            var text = box.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "PART_Placeholder");
            var brush = Assert.IsAssignableFrom<ISolidColorBrush>(text.Foreground);
            var alpha = brush.Color.A / 255.0 * brush.Opacity * text.Opacity;

            Assert.True(ContrastRatio(brush.Color, Color.Parse(field), alpha) >= minimum);
            Assert.True(alpha < ((ISolidColorBrush)Application.Current.FindResource("TextFaintBrush")!).Opacity);
        }
        finally { window.Close(); }
    }

    [Fact]
    public void HighlightText_IsReadableInLight_AndFollowsACustomTheme()
    {
        var app = Application.Current!;
        app.RequestedThemeVariant = ThemeVariant.Light;
        Assert.True(ContrastRatio(HighlightText(), Color.Parse("#E2E2E2"), 1) >= 4.5);

        try
        {
            ThemeRegistry.Apply(new Dictionary<string, Color> { ["HighlightColor"] = Colors.Teal });
            Assert.Equal(Colors.Teal, HighlightText());
        }
        finally { ThemeRegistry.Clear(); }

        Assert.Equal(Color.Parse("#7A5600"), HighlightText());

        Color HighlightText() => ((ISolidColorBrush)app.FindResource("HighlightTextBrush")!).Color;
    }

    private static double ContrastRatio(Color foreground, Color background, double alpha)
    {
        double Mix(byte f, byte b) => (alpha * f + (1 - alpha) * b) / 255;
        static double Linear(double c) => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        static double Luminance(double r, double g, double b) =>
            0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);

        var text = Luminance(Mix(foreground.R, background.R), Mix(foreground.G, background.G),
            Mix(foreground.B, background.B));
        var behind = Luminance(background.R / 255.0, background.G / 255.0, background.B / 255.0);
        return (Math.Max(text, behind) + 0.05) / (Math.Min(text, behind) + 0.05);
    }
}
