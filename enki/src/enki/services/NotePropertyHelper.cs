using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using YamlDotNet.Serialization;

namespace enki.Services;

/// <summary>Lee propiedades del frontmatter de la nota sin almacenar una segunda copia persistente.
/// Las ediciones sustituyen solo la clave indicada y conservan el resto del YAML y del Markdown.</summary>
public static class NotePropertyHelper
{
    private static readonly IDeserializer Deserializer = new DeserializerBuilder().Build();
    private static readonly Regex KeyPattern = new("^[A-Za-z][A-Za-z0-9_-]*$", RegexOptions.Compiled);

    public static Dictionary<string, string> Extract(string content)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        content = (content ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        if (!TryFindBlock(content, out var start, out var end)) return result;
        try
        {
            var yaml = content[start..end];
            var map = Deserializer.Deserialize<Dictionary<object, object>>(yaml);
            if (map is null) return result;
            foreach (var (rawKey, rawValue) in map)
            {
                var key = Convert.ToString(rawKey, CultureInfo.InvariantCulture);
                if (string.IsNullOrWhiteSpace(key) || key.Equals("tags", StringComparison.OrdinalIgnoreCase)) continue;
                result[key] = Format(rawValue);
            }
        }
        catch (YamlDotNet.Core.YamlException)
        {
            // Una nota externa con YAML incompleto sigue abriéndose; el editor Markdown puede repararla.
        }
        return result;
    }

    public static string Set(string content, string key, string? value)
    {
        key = (key ?? string.Empty).Trim();
        if (!KeyPattern.IsMatch(key) || key.Equals("tags", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Nombre de propiedad no válido.", nameof(key));
        content ??= string.Empty;
        var normalized = content.Replace("\r\n", "\n").Replace('\r', '\n');
        if (TryFindBlock(normalized, out var start, out var end))
        {
            try { Deserializer.Deserialize<object>(normalized[start..end]); }
            catch (YamlDotNet.Core.YamlException ex)
            {
                throw new FormatException("El frontmatter YAML debe repararse antes de editar propiedades.", ex);
            }
        }
        return NoteFrontMatterEditor.Set(content, key, value is null ? null : JsonSerializer.Serialize(value));
    }

    private static bool TryFindBlock(string content, out int start, out int end)
    {
        start = 4;
        end = -1;
        if (!content.StartsWith("---\n", StringComparison.Ordinal)) return false;
        var lines = content.IndexOf("\n---", start, StringComparison.Ordinal);
        if (lines < 0 || (lines + 4 < content.Length && content[lines + 4] != '\n')) return false;
        end = lines;
        return true;
    }

    private static string Format(object? value) => value switch
    {
        null => string.Empty,
        string s => s,
        DateTime date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        IDictionary map => "{" + string.Join(", ", map.Keys.Cast<object>().Select(key => $"{Format(key)}: {Format(map[key])}")) + "}",
        IEnumerable sequence => string.Join(", ", sequence.Cast<object?>().Select(Format)),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };
}
