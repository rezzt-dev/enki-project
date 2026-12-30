using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace enki.Services;

/// <summary>Valida SVG antes de entregarlo al rasterizador: sin DTD, entidades externas, código,
/// documentos incrustados ni referencias a archivos o servidores. Solo admite referencias al propio
/// documento y mapas de bits incrustados. Nunca modifica el archivo original del usuario.</summary>
internal static class SvgSafety
{
    private static readonly string[] RasterTypes = ["png", "jpeg", "gif", "webp"];
    private static readonly Regex CssComments = new(@"/\*.*?\*/", RegexOptions.Singleline, RegexSafety.MatchTimeout);
    private static readonly Regex CssUrls = new(@"url\s*\((?<value>[^)]*)\)", RegexOptions.IgnoreCase, RegexSafety.MatchTimeout);

    internal static byte[] Validate(byte[] data)
    {
        if (data.Length > 16 * 1024 * 1024) throw new InvalidDataException("SVG demasiado grande.");
        try
        {
            using var stream = new MemoryStream(data, writable: false);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16 * 1024 * 1024
            });
            var document = XDocument.Load(reader);
            if (document.Root?.Name.LocalName != "svg") throw new InvalidDataException("No es un documento SVG.");
            document.DescendantNodes().OfType<XProcessingInstruction>().Remove();
            foreach (var element in document.Root.DescendantsAndSelf())
            {
                if (element.Name.LocalName.ToLowerInvariant() is "script" or "foreignobject" or "iframe" or "object" or "embed" or "include")
                    throw new InvalidDataException("El SVG contiene contenido activo.");
                if (element.Name.LocalName.Equals("style", StringComparison.OrdinalIgnoreCase)) CheckCss(element.Value);
                foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    var name = attribute.Name.LocalName;
                    if (attribute.Name == XNamespace.Xml + "base")
                        throw new InvalidDataException("El SVG no puede cambiar la base de sus recursos.");
                    if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("El SVG contiene eventos ejecutables.");
                    var value = attribute.Value.Trim();
                    if (name.Equals("href", StringComparison.OrdinalIgnoreCase) || name.Equals("src", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!value.StartsWith('#') && !IsEmbeddedRaster(value))
                            throw new InvalidDataException("El SVG hace referencia a un recurso externo.");
                    }
                    CheckCss(value);
                }
            }
            // Se vuelve a serializar el árbol validado: el rasterizador no recibe instrucciones XML.
            return Encoding.UTF8.GetBytes(document.Root.ToString(SaveOptions.DisableFormatting));
        }
        catch (Exception ex) when (ex is XmlException or RegexMatchTimeoutException)
        {
            throw new InvalidDataException("SVG no válido o demasiado complejo.", ex);
        }
    }

    private static bool IsEmbeddedRaster(string value) =>
        RasterTypes.Any(type => value.StartsWith($"data:image/{type};base64,", StringComparison.OrdinalIgnoreCase));

    private static void CheckCss(string value)
    {
        value = CssComments.Replace(value, string.Empty);
        if (value.Contains('\\') || value.Contains("@import", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("El SVG contiene estilos externos u ofuscados.");
        foreach (Match match in CssUrls.Matches(value))
            if (!match.Groups["value"].Value.Trim().Trim('\'', '"').StartsWith('#'))
                throw new InvalidDataException("El SVG contiene una URL externa.");
    }
}
