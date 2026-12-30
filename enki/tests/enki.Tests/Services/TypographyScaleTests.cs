using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Xunit;

namespace enki.Tests.Services;

/// <summary>La interfaz usa ocho tamaños de texto (<c>styles/Typography.axaml</c>). Un <c>FontSize</c> escrito a
/// mano en una vista o un estilo falla aquí, salvo las excepciones con motivo.</summary>
public class TypographyScaleTests
{
    private static readonly string s_sourceDirectory = Path.GetFullPath(
        Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "..", "src", "enki"));

    private static string ThisFile([CallerFilePath] string path = "") => path;

    [Fact]
    public void Scale_HasExactlyEightSteps()
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var sizes = XDocument.Load(Path.Combine(s_sourceDirectory, "styles", "Typography.axaml"))
            .Descendants(x + "Double").Select(e => e.Value).ToArray();

        Assert.Equal(["9.5", "10.5", "11.5", "12.5", "13.5", "16", "22", "34"], sizes);
    }

    [Fact]
    public void Views_DoNotHardcodeFontSizes()
    {
        var separator = Path.DirectorySeparatorChar;
        var offenders = Directory.EnumerateFiles(s_sourceDirectory, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{separator}obj{separator}") && !path.Contains($"{separator}bin{separator}"))
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants()
                .Where(element => element.Attributes().Any(a => IsLiteralSize(element, a)) && !IsAllowed(element))
                .Select(element => $"{Path.GetFileName(path)}:{((System.Xml.IXmlLineInfo)element).LineNumber}"))
            .ToArray();

        Assert.Empty(offenders);
    }

    /// <summary>Dentro de una plantilla, un <c>DynamicResource</c> pierde ante el <c>FontSize</c> de la clase del
    /// control y el tamaño declarado en la vista se ignora sin aviso.</summary>
    [Fact]
    public void Views_ReadTheScaleAsStaticResources()
    {
        var offenders = Directory.EnumerateFiles(Path.Combine(s_sourceDirectory, "views"), "*.axaml", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("FontSize=\"{DynamicResource"))
            .Select(Path.GetFileName).ToArray();

        Assert.Empty(offenders);
    }

    private static bool IsLiteralSize(XElement element, XAttribute attribute)
    {
        var isSize = attribute.Name.LocalName is "FontSize" or "LabelFontSize"
            || (attribute.Name.LocalName == "Value"
                && element.Attribute("Property")?.Value is "FontSize" or "LabelFontSize");
        return isSize && attribute.Value.Length > 0 && char.IsAsciiDigit(attribute.Value[0]);
    }

    /// <summary>La marca, los editores (el usuario elige su tamaño) y la miniatura del Panel de inicio en
    /// Ajustes, que dibuja la interfaz a escala reducida.</summary>
    private static bool IsAllowed(XElement element)
    {
        if (element.Name.LocalName == "TextEditor") return true;
        if (element.Attribute("Text")?.Value is "E" or "ENKI") return true;
        return double.Parse(element.Attribute("FontSize")?.Value ?? "99",
            System.Globalization.CultureInfo.InvariantCulture) < 9;
    }
}
