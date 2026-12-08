using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia;
using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>Forma de la interfaz (Cuadrada / Redondeada): la escala de radios, la correspondencia entre los
/// tokens de <c>styles/Shape.axaml</c> y <see cref="ShapeService"/>, el valor por defecto persistido y que
/// ningún estilo ni vista vuelva a fijar un radio literal.</summary>
public class ShapeServiceTests
{
    private static readonly string SourceDirectory = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "enki"));

    private static IEnumerable<string> AxamlFiles() =>
        Directory.EnumerateFiles(SourceDirectory, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    [Theory]
    [InlineData(null, CornerStyle.Square)]
    [InlineData("", CornerStyle.Square)]
    [InlineData("Square", CornerStyle.Square)]
    [InlineData("Rounded", CornerStyle.Rounded)]
    [InlineData("rounded", CornerStyle.Rounded)]
    [InlineData("Pill", CornerStyle.Square)]
    [InlineData("42", CornerStyle.Square)]
    public void Parse_FallsBackToSquareForAnythingUnknown(string? stored, CornerStyle expected) =>
        Assert.Equal(expected, ShapeService.Parse(stored));

    [Fact]
    public void AppSettings_DefaultsToSquare() =>
        Assert.Equal(CornerStyle.Square, ShapeService.Parse(new AppSettings().InterfaceCornerStyle));

    /// <summary>La única excepción es la casilla de Fluent: en Cuadrado conserva el 3 de fábrica de Fluent
    /// (ese modo no cambia ni un píxel respecto al diseño original) y en Redondeado usa la escala S.</summary>
    private const string FluentGlyph = "RadiusFluentGlyph";

    [Fact]
    public void SquareMode_EveryTokenIsZero_ExceptTheFluentGlyphDefault()
    {
        foreach (var token in ShapeService.Tokens.Keys.Where(t => t != FluentGlyph))
            Assert.Equal(new CornerRadius(0), ShapeService.GetRadius(token, CornerStyle.Square));
        Assert.Equal(new CornerRadius(3), ShapeService.GetRadius(FluentGlyph, CornerStyle.Square));
        Assert.Equal(new CornerRadius(5), ShapeService.GetRadius(FluentGlyph, CornerStyle.Rounded));
    }

    [Fact]
    public void RoundedMode_OnlyUsesTheScaleZeroTenFifteenTwenty()
    {
        var allowed = new[] { 0d, 5d, 8d, 12d };
        foreach (var (token, pair) in ShapeService.Tokens)
        {
            var r = pair.Rounded;
            foreach (var corner in new[] { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft })
                Assert.True(allowed.Contains(corner), $"{token} usa {corner}, fuera de la escala 0/5/8/12");
        }
    }

    [Fact]
    public void RoundedMode_MatchesTheScaleTable()
    {
        Assert.Equal(new CornerRadius(0), ShapeService.GetRadius("RadiusNone", CornerStyle.Rounded));
        Assert.Equal(new CornerRadius(5), ShapeService.GetRadius("RadiusControlS", CornerStyle.Rounded));
        Assert.Equal(new CornerRadius(8), ShapeService.GetRadius("RadiusControl", CornerStyle.Rounded));
        Assert.Equal(new CornerRadius(8), ShapeService.GetRadius("RadiusSurface", CornerStyle.Rounded));
        Assert.Equal(new CornerRadius(12), ShapeService.GetRadius("RadiusSurfaceL", CornerStyle.Rounded));
    }

    [Fact]
    public void ShapeAxaml_DeclaresExactlyTheServiceTokens_AtTheirSquareValue()
    {
        var document = XDocument.Load(Path.Combine(SourceDirectory, "styles", "Shape.axaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var declared = document.Root!.Elements()
            .Where(e => e.Name.LocalName == "CornerRadius")
            .ToDictionary(e => (string)e.Attribute(x + "Key")!, e => e.Value.Trim());

        Assert.Equal(ShapeService.Tokens.Keys.OrderBy(k => k), declared.Keys.OrderBy(k => k));
        foreach (var (key, value) in declared)
            Assert.Equal(ShapeService.GetRadius(key, CornerStyle.Square).TopLeft.ToString("0"), value);
    }

    [Fact]
    public void NoStyleOrViewSetsALiteralRadius_ExceptTheCircularIndicators()
    {
        // Círculos y puntos que ya lo eran y no cambian con la forma (documentados en Styles.axaml):
        // selector de color de capa (8), insignia «hoy» del calendario (11) y punto del mini-calendario (2).
        var allowedLiterals = new[]
        {
            ("Styles.axaml", "8"), ("Styles.axaml", "11"), ("Styles.axaml", "2"),
        };
        var literal = new Regex(@"(?:CornerRadius=""|Property=""CornerRadius""\s+Value="")(\d[\d.,\s]*)""");
        var found = new List<(string File, string Value)>();
        foreach (var path in AxamlFiles())
            foreach (Match match in literal.Matches(File.ReadAllText(path)))
                found.Add((Path.GetFileName(path), match.Groups[1].Value.Trim()));

        Assert.Equal(allowedLiterals.OrderBy(t => t), found.OrderBy(t => t));
    }
}
