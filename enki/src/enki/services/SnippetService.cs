using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace enki.Services;

/// <summary>Un snippet del vault: la abreviatura (sin el <c>;</c>) y el texto al que se expande.</summary>
public sealed record Snippet(string Name, string Content);

/// <summary>Abreviaturas de texto del usuario (FC-04). Cada snippet es un archivo Markdown en
/// <c>&lt;vault&gt;/.enki/snippets/</c> cuyo nombre es la abreviatura (<c>firma.md</c> se escribe
/// <c>;firma</c>), así viajan con el vault y se pueden editar con cualquier editor. Sin estado propio: lee el
/// disco en cada consulta, de modo que un snippet creado fuera de Enki funciona al momento.</summary>
public sealed class SnippetService(VaultService vaultService)
{
    /// <summary>Carácter que precede a la abreviatura. Obligatorio para que una palabra normal no se expanda
    /// nunca por casualidad.</summary>
    public const char TriggerPrefix = ';';

    public const int MaximumNameLength = 40;

    /// <summary>Límite del contenido: un snippet es un fragmento, no una nota; también evita que un archivo
    /// enorme dejado en la carpeta congele el editor al expandirse.</summary>
    public const int MaximumContentLength = 20_000;

    private static readonly Regex NamePattern = new(@"^[\p{L}\p{N}_-]{1," + MaximumNameLength + "}$",
        RegexOptions.CultureInvariant, RegexSafety.MatchTimeout);

    public string Directory => Path.Combine(vaultService.VaultPath, ".enki", "snippets");

    public bool IsAvailable => vaultService.IsVaultConfigured;

    public static bool IsValidName(string? name) => name is not null && NamePattern.IsMatch(name);

    /// <summary>Todos los snippets válidos del vault, por orden alfabético. Los archivos con un nombre que no
    /// sirve como abreviatura se ignoran en vez de fallar.</summary>
    public List<Snippet> List()
    {
        if (!IsAvailable || !System.IO.Directory.Exists(Directory)) return [];
        var result = new List<Snippet>();
        foreach (var path in System.IO.Directory.EnumerateFiles(Directory, "*.md", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (!IsValidName(name)) continue;
            if (ReadFile(path) is { } content) result.Add(new Snippet(name, content));
        }
        return result.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Contenido de un snippet, o null si no existe. Prueba primero el nombre exacto y después sin
    /// distinguir mayúsculas, para que <c>;Firma</c> encuentre <c>firma.md</c> también en Linux.</summary>
    public string? TryGet(string name)
    {
        if (!IsAvailable || !IsValidName(name)) return null;
        var exact = Path.Combine(Directory, name + ".md");
        if (File.Exists(exact)) return ReadFile(exact);
        if (!System.IO.Directory.Exists(Directory)) return null;
        var match = System.IO.Directory.EnumerateFiles(Directory, "*.md", SearchOption.TopDirectoryOnly)
            .FirstOrDefault(p => string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase));
        return match is null ? null : ReadFile(match);
    }

    /// <summary>Crea o actualiza un snippet. Con <paramref name="previousName"/> distinto, lo renombra; un
    /// nombre ya usado por otro snippet se rechaza en vez de sobrescribirlo.</summary>
    public Snippet Save(string? previousName, string name, string content)
    {
        if (!IsAvailable) throw new VaultUnavailableException(vaultService.VaultPath);
        name = name.Trim().TrimStart(TriggerPrefix);
        if (!IsValidName(name)) throw new ArgumentException("Nombre de snippet no válido.", nameof(name));
        if (content.Length > MaximumContentLength) throw new ArgumentException("El snippet es demasiado largo.", nameof(content));

        System.IO.Directory.CreateDirectory(Directory);
        var target = Path.Combine(Directory, name + ".md");
        var renaming = previousName is not null && !string.Equals(previousName, name, StringComparison.Ordinal);
        var sameFileDifferentCase = renaming && string.Equals(previousName, name, StringComparison.OrdinalIgnoreCase);
        if ((previousName is null || renaming) && !sameFileDifferentCase && TryGet(name) is not null)
            throw new DuplicateSnippetException(name);

        var normalized = content.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (renaming && Path.Combine(Directory, previousName + ".md") is var old && File.Exists(old))
        {
            if (sameFileDifferentCase)
            {
                // Cambiar solo mayúsculas en un sistema que no las distingue necesita un paso intermedio.
                var temporary = Path.Combine(Directory, "." + Guid.NewGuid().ToString("N") + ".tmp");
                File.Move(old, temporary);
                File.Move(temporary, target);
            }
            else
            {
                File.Move(old, target);
            }
        }
        DurableFile.WriteAllTextAtomic(target, normalized);
        return new Snippet(name, normalized);
    }

    public void Delete(string name)
    {
        if (!IsAvailable || !IsValidName(name)) return;
        var path = Path.Combine(Directory, name + ".md");
        if (File.Exists(path)) File.Delete(path);
    }

    private static string? ReadFile(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.Length > MaximumContentLength * 4L) return null;
            var text = File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
            // Casi todos los editores terminan el archivo con un salto de línea que no forma parte del texto.
            if (text.EndsWith('\n')) text = text[..^1];
            return text.Length > MaximumContentLength ? text[..MaximumContentLength] : text;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Warning($"No se pudo leer el snippet '{path}'", ex);
            return null;
        }
    }
}

/// <summary>Ya existe otro snippet con ese nombre.</summary>
public sealed class DuplicateSnippetException(string name) : IOException($"Ya existe un snippet llamado '{name}'.")
{
    public string Name { get; } = name;
}

/// <summary>Resultado de expandir un snippet: el texto que sustituye a <c>;nombre</c> y dónde dejar el cursor.</summary>
public readonly record struct SnippetExpansion(int Start, int Length, string Text, int CaretOffset);

/// <summary>Detección y expansión de snippets al escribir (FC-04). Lógica pura sobre el texto del documento,
/// sin controles de interfaz, para poder probarla sin abrir el editor.</summary>
public static class SnippetExpander
{
    /// <summary>La abreviatura justo antes del cursor: <c>;nombre</c> al principio de la línea o tras un
    /// espacio o un signo de apertura. Devuelve su inicio (el <c>;</c>) y el nombre.</summary>
    public static (int Start, string Name)? FindTrigger(string text, int caret)
    {
        if (caret <= 1 || caret > text.Length) return null;
        var index = caret - 1;
        while (index >= 0 && IsNameChar(text[index])) index--;
        if (index < 0 || text[index] != SnippetService.TriggerPrefix) return null;
        var nameLength = caret - index - 1;
        if (nameLength is 0 or > SnippetService.MaximumNameLength) return null;
        if (index > 0 && !IsBoundary(text[index - 1])) return null;
        return (index, text.Substring(index + 1, nameLength));
    }

    /// <summary>Si <paramref name="offset"/> cae dentro del frontmatter, de un bloque de código cercado o de
    /// un fragmento de código en línea. Ahí nunca se expande: un <c>;</c> en código es código.</summary>
    public static bool IsInCodeOrFrontMatter(string text, int offset)
    {
        offset = Math.Clamp(offset, 0, text.Length);
        var lineStart = 0;
        var inFence = false;
        var fenceMarker = '\0';
        var fenceLength = 0;
        var lineNumber = 0;
        var inFrontMatter = false;

        while (lineStart <= offset)
        {
            var lineEnd = text.IndexOf('\n', lineStart);
            if (lineEnd < 0) lineEnd = text.Length;
            var line = text.AsSpan(lineStart, lineEnd - lineStart).TrimEnd('\r');
            var isCurrentLine = offset <= lineEnd;
            var trimmed = line.TrimStart();

            if (lineNumber == 0 && line.TrimEnd().SequenceEqual("---"))
            {
                inFrontMatter = true;
                if (isCurrentLine) return true;
            }
            else if (inFrontMatter)
            {
                if (isCurrentLine) return true;
                if (line.TrimEnd().SequenceEqual("---") || line.TrimEnd().SequenceEqual("...")) inFrontMatter = false;
            }
            else if (FenceRun(trimmed) is { } fence && (!inFence || (fence.Marker == fenceMarker && fence.Length >= fenceLength)))
            {
                if (isCurrentLine) return true;
                if (inFence) inFence = false;
                else { inFence = true; fenceMarker = fence.Marker; fenceLength = fence.Length; }
            }
            else if (isCurrentLine)
            {
                if (inFence) return true;
                return IsInsideInlineCode(line[..Math.Min(line.Length, offset - lineStart)]);
            }

            if (isCurrentLine) return inFence;
            lineStart = lineEnd + 1;
            lineNumber++;
        }
        return inFence;
    }

    /// <summary>Expande <paramref name="content"/> con las variables de las plantillas
    /// (<see cref="NoteTemplateRenderer"/>): <c>{{date}}</c>, <c>{{time}}</c>, <c>{{title}}</c>,
    /// <c>{{cursor}}</c>… Sin marca de cursor, este queda al final del texto insertado.</summary>
    public static SnippetExpansion Expand(int start, int length, string content, string title, DateTime now)
    {
        var rendered = NoteTemplateRenderer.Render(content, title, now);
        return new SnippetExpansion(start, length, rendered.Content, rendered.CaretOffset ?? rendered.Content.Length);
    }

    private static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '-';

    private static bool IsBoundary(char c) => char.IsWhiteSpace(c) || c is '(' or '[' or '{' or '"' or '\'' or '«' or '“' or '>';

    private static (char Marker, int Length)? FenceRun(ReadOnlySpan<char> trimmed)
    {
        if (trimmed.Length < 3 || trimmed[0] is not ('`' or '~')) return null;
        var marker = trimmed[0];
        var count = 0;
        while (count < trimmed.Length && trimmed[count] == marker) count++;
        return count >= 3 ? (marker, count) : null;
    }

    private static bool IsInsideInlineCode(ReadOnlySpan<char> beforeCaret)
    {
        var ticks = 0;
        foreach (var c in beforeCaret) if (c == '`') ticks++;
        return ticks % 2 == 1;
    }
}
