using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace enki.Services;

/// <summary>Lectura y edición localizada del frontmatter YAML de etiquetas en notas Markdown. La lectura reutiliza YamlDotNet;
/// la escritura conserva los rangos ajenos al campo. Reconoce el bloque <c>---...---</c> inicial y la clave <c>tags</c>.</summary>
public static class NoteTagHelper
{
    /// <summary>Extrae la lista de etiquetas del frontmatter inicial de una nota. Si no hay frontmatter,
    /// si no se cierra, o no contiene una clave <c>tags</c>, devuelve una lista vacía.</summary>
    public static List<string> ExtractTags(string content)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(content)) return result;

        var normalized = NormalizeLineEndings(content);
        if (!normalized.StartsWith("---\n", StringComparison.Ordinal)) return result;

        var close = normalized.IndexOf("\n---", 4, StringComparison.Ordinal);
        if (close < 0) return result;

        var after = close + 4;
        if (after < normalized.Length && normalized[after] != '\n') return result;
        try
        {
            var yaml = new YamlStream();
            yaml.Load(new StringReader(normalized.Substring(4, close - 4)));
            if (yaml.Documents.FirstOrDefault()?.RootNode is not YamlMappingNode map) return result;
            foreach (var entry in map.Children)
            {
                if (entry.Key is not YamlScalarNode key || !string.Equals(key.Value, "tags", StringComparison.OrdinalIgnoreCase)) continue;
                if (entry.Value is YamlSequenceNode sequence)
                    foreach (var item in sequence.Children.OfType<YamlScalarNode>()) AddIfValid(result, item.Value ?? string.Empty);
                break;
            }
        }
        catch (YamlException) { /* El YAML incompleto se conserva y se puede reparar en la fuente. */ }
        return result;
    }

    /// <summary>Devuelve una copia del contenido con el frontmatter de etiquetas actualizado. Si
    /// <paramref name="tags"/> está vacío, quita solo la clave <c>tags</c> (y su lista YAML, si la tenía en
    /// forma de lista) conservando el resto de claves del frontmatter (<c>aliases</c>, <c>created</c>, ...);
    /// solo si no queda ninguna otra clave se retira el bloque <c>---...---</c> por completo. Antes de la
    /// Fase 5 (docs/analisis-proyecto/roadmap.md) esto borraba siempre el frontmatter entero al vaciar las
    /// etiquetas, perdiendo cualquier otra clave que hubiera. Si no hay frontmatter, lo inserta al inicio
    /// del documento.</summary>
    public static string SetTags(string content, IReadOnlyList<string> tags)
    {
        content ??= string.Empty;
        var cleanTags = NormalizeTags(tags);
        // Ningún cambio semántico debe normalizar el archivo ni su frontmatter.
        if (cleanTags.SequenceEqual(ExtractTags(content), StringComparer.OrdinalIgnoreCase)) return content;
        return NoteFrontMatterEditor.Set(content, "tags", cleanTags.Count == 0 ? null
            : "[" + string.Join(", ", cleanTags.Select(tag => tag.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '/')
                ? tag : JsonSerializer.Serialize(tag))) + "]");
    }

    /// <summary>Devuelve el contenido sin el bloque <c>---...---</c> inicial ni la línea en blanco
    /// que le sigue. Si no hay frontmatter, devuelve el contenido original.</summary>
    public static string StripFrontMatter(string content)
    {
        var normalized = NormalizeLineEndings(content ?? string.Empty);
        if (!normalized.StartsWith("---\n", StringComparison.Ordinal)) return normalized;

        var close = normalized.IndexOf("\n---", 4, StringComparison.Ordinal);
        if (close < 0) return normalized;

        var afterClose = close + 4;
        if (afterClose < normalized.Length && normalized[afterClose] == '\n') afterClose++;

        return normalized[afterClose..].TrimStart();
    }

    private static void AddIfValid(List<string> result, string raw)
    {
        var item = raw.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(item)) return;
        if (!result.Contains(item, StringComparer.OrdinalIgnoreCase)) result.Add(item);
    }

    private static List<string> NormalizeTags(IReadOnlyList<string>? tags)
    {
        var result = new List<string>();
        if (tags is null) return result;
        foreach (var t in tags)
        {
            var clean = t?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(clean)) continue;
            if (!result.Contains(clean, StringComparer.Ordinal)) result.Add(clean);
        }
        return result;
    }

    private static string NormalizeLineEndings(string content) => content.Replace("\r\n", "\n").Replace('\r', '\n');
}
