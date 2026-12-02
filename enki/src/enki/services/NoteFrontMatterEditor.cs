using System;
using System.Collections.Generic;
using System.Linq;

namespace enki.Services;

/// <summary>Edición localizada de una clave YAML sencilla. El resto de líneas conserva literalmente
/// espacios, comentarios, claves desconocidas y sus propios delimitadores, también en notas mixtas.</summary>
internal static class NoteFrontMatterEditor
{
    private readonly record struct Line(int Start, int End, string Text, string Newline);

    internal static string Set(string content, string key, string? value)
    {
        var lines = ReadLines(content);
        var newline = lines.Select(l => l.Newline).FirstOrDefault(n => n.Length > 0) ?? "\n";
        if (lines.Count == 0 || lines[0].Text != "---")
            return value is null ? content : $"---{newline}{key}: {value}{newline}---{newline}{newline}{content}";
        var close = lines.FindIndex(1, l => l.Text is "---" or "...");
        if (close < 0) throw new FormatException("El frontmatter YAML debe cerrarse antes de editar sus campos.");
        var index = lines.FindIndex(1, close - 1, l => IsKey(l.Text, key));
        if (index < 0)
            return value is null ? content : content.Insert(lines[close].Start, $"{key}: {value}{newline}");

        var originalValue = lines[index].Text[(lines[index].Text.IndexOf(':') + 1)..].TrimStart();
        if (originalValue.StartsWith('&') || originalValue.StartsWith('*') || originalValue.StartsWith('!'))
            throw new FormatException("Los campos YAML con anclas, alias o tipos explícitos se editan en la fuente.");

        var remove = new HashSet<int> { index };
        for (var i = index + 1; i < close; i++)
        {
            var text = lines[i].Text;
            if (string.IsNullOrWhiteSpace(text) || text.TrimStart().StartsWith('#')) continue;
            if (!char.IsWhiteSpace(text[0]) && !text.StartsWith("- ", StringComparison.Ordinal)) break;
            remove.Add(i);
        }
        var comment = InlineComment(lines[index].Text);
        var output = new System.Text.StringBuilder(content.Length);
        for (var i = 0; i < lines.Count; i++)
        {
            if (!remove.Contains(i)) { output.Append(content, lines[i].Start, lines[i].End - lines[i].Start); continue; }
            if (i == index)
            {
                if (value is not null) output.Append(key).Append(": ").Append(value).Append(comment).Append(lines[i].Newline);
                else if (comment.Length > 0) output.Append(comment.TrimStart()).Append(lines[i].Newline);
            }
        }
        var result = output.ToString();
        // Solo se retira un bloque vacío; un comentario por sí solo sigue siendo contenido del usuario.
        if (value is null && Enumerable.Range(1, close - 1).All(i => remove.Contains(i) || string.IsNullOrWhiteSpace(lines[i].Text))
            && comment.Length == 0)
        {
            var body = lines[close].End;
            if (close + 1 < lines.Count && lines[close + 1].Text.Length == 0) body = lines[close + 1].End;
            return content[body..];
        }
        return result;
    }

    private static bool IsKey(string text, string key) => text.Length > 0 && !char.IsWhiteSpace(text[0])
        && text.IndexOf(':') is var colon && colon > 0 && text[..colon].Trim().Equals(key, StringComparison.OrdinalIgnoreCase);

    private static string InlineComment(string text)
    {
        char quote = '\0';
        for (var i = text.IndexOf(':') + 1; i < text.Length; i++)
        {
            var c = text[i];
            if (quote == '"' && c == '\\') { i++; continue; }
            if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
            if (c is '\'' or '"') quote = c;
            else if (c == '#' && i > 0 && char.IsWhiteSpace(text[i - 1])) return " " + text[i..];
        }
        return string.Empty;
    }

    private static List<Line> ReadLines(string content)
    {
        var lines = new List<Line>();
        for (var start = 0; start < content.Length;)
        {
            var end = start;
            while (end < content.Length && content[end] is not ('\r' or '\n')) end++;
            var after = end;
            if (after < content.Length && content[after++] == '\r' && after < content.Length && content[after] == '\n') after++;
            lines.Add(new(start, after, content[start..end], content[end..after]));
            start = after;
        }
        return lines;
    }
}
