using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using enki.Services;
using Xunit;

namespace enki.Tests.Views;

/// <summary>Los tokens de la interfaz mejorada, leídos del fichero real: texto a 4,5:1 sobre marco, lienzo,
/// elevado y campos, borde de campo a 3:1 y una escala tipográfica de ocho tamaños desde 11.</summary>
public class EnhancedTokensTests
{
    private static readonly string Styles = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "enki", "styles"));

    private static readonly string Tokens = File.ReadAllText(Path.Combine(Styles, "enhanced", "Tokens.axaml"));
    private static readonly string Colors = File.ReadAllText(Path.Combine(Styles, "Colors.axaml"));

    private static readonly string[] Backgrounds =
        ["SidebarBackgroundColor", "AppBackgroundColor", "PanelBackgroundColor", "InputBackgroundColor"];

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void Text_ReachesFourAndAHalfOnEveryBackground(string theme)
    {
        var block = Theme(Tokens, theme);
        var text = new Dictionary<string, (string Color, double Opacity)>
        {
            ["TextPrimary"] = (Color(block, "TextPrimaryColor"), 1),
            ["TextSecondary"] = (Color(block, "TextSecondaryColor"), 1),
            ["TextFaint"] = (Color(block, "TextSecondaryColor"), Opacity(block, "TextFaintBrush")),
            ["Placeholder"] = (Color(block, "TextSecondaryColor"), Opacity(block, "PlaceholderBrush")),
        };

        foreach (var background in Backgrounds.Select(key => (Key: key, Color: Color(block, key))))
            foreach (var (name, (color, opacity)) in text)
                AssertContrast(color, opacity, background.Color, 4.5, $"{theme}: {name} sobre {background.Key}");
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void FieldBorder_ReachesThreeAgainstWhatSurroundsIt(string theme)
    {
        var block = Theme(Tokens, theme);
        var ink = Color(Theme(Colors, theme), "InkColor");
        var opacity = Opacity(block, "FieldBorderBrush");

        foreach (var key in Backgrounds)
            AssertContrast(ink, opacity, Color(block, key), 3, $"{theme}: borde de campo sobre {key}");
    }

    [Fact]
    public void TypeScale_HasEightGrowingSizesFromEleven()
    {
        var sizes = Regex.Matches(Tokens, @"<x:Double x:Key=""FontSize\w+"">([\d.]+)</x:Double>")
            .Select(match => double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToList();

        Assert.Equal([11, 11.5, 12, 13, 14, 16, 20, 26], sizes);
    }

    private static string Theme(string content, string theme)
    {
        var block = Regex.Match(content, $@"<ResourceDictionary x:Key=""{theme}"">(.*?)</ResourceDictionary>",
            RegexOptions.Singleline);
        Assert.True(block.Success, $"Falta el tema {theme}.");
        return block.Groups[1].Value;
    }

    private static string Color(string block, string key)
    {
        var match = Regex.Match(block, $@"<Color x:Key=""{key}"">(#[0-9A-Fa-f]{{6}})</Color>");
        Assert.True(match.Success, $"Falta el color {key}.");
        return match.Groups[1].Value;
    }

    private static double Opacity(string block, string key)
    {
        var match = Regex.Match(block, $@"<SolidColorBrush x:Key=""{key}""[^>]*Opacity=""([\d.]+)""");
        Assert.True(match.Success, $"Falta el pincel {key}.");
        return double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    // Un color con opacidad se ve mezclado con su fondo, y es esa mezcla la que tiene que leerse.
    private static void AssertContrast(string color, double opacity, string background, double minimum, string what)
    {
        var seen = "#" + string.Concat(Enumerable.Range(0, 3).Select(channel =>
        {
            var over = Convert.ToInt32(color.Substring(1 + channel * 2, 2), 16);
            var under = Convert.ToInt32(background.Substring(1 + channel * 2, 2), 16);
            return ((int)Math.Round(over * opacity + under * (1 - opacity))).ToString("X2", CultureInfo.InvariantCulture);
        }));
        Assert.True(HexColorUtility.TryGetContrastRatio(seen, background, out var ratio));
        Assert.True(ratio >= minimum, $"{what}: {ratio:0.00}:1, hace falta {minimum}:1.");
    }
}
