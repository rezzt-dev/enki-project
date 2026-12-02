using System;
using System.Globalization;
using System.Linq;
using AvaloniaEdit.Document;
using enki.Services;

namespace enki.Views.Editor.Markdown;

public sealed record MdEditableImage(MdSpan Span, string Alt, bool IsWiki);

/// <summary>Modifica solo la etiqueta de una imagen: su destino, título y archivo permanecen intactos.</summary>
public static class MarkdownImageEditing
{
    public static MdEditableImage? At(TextDocument document, int offset)
    {
        var line = document.GetLineByOffset(offset);
        var fences = MarkdownLineParser.ComputeFences(document.Text);
        var fence = fences.TryGetValue(line.LineNumber, out var value) ? value : default;
        if (fence.IsCode) return null;
        var model = MarkdownLineParser.Parse(document.GetText(line), line.Offset, fence);
        var span = model.Spans.FirstOrDefault(s => s.Kind == MdSpanKind.Image && offset >= s.Start && offset <= s.End
            && !NoteAttachmentService.IsAttachmentTarget(s.LinkTarget ?? string.Empty));
        if (span is null) return null;
        var wiki = document.GetText(span.Start, Math.Min(3, span.End - span.Start)) == "![[";
        var alt = document.GetText(span.ContentStart, span.ContentEnd - span.ContentStart);
        return new(span, wiki ? alt : UnescapeAlt(alt), wiki);
    }

    public static MdSelection? SetProperties(TextDocument document, int offset, string alt, int width, int height)
    {
        if (At(document, offset) is not { } image) return null;
        width = Math.Clamp(width, 0, 8192);
        height = width == 0 ? 0 : Math.Clamp(height, 0, 8192);
        var suffix = width == 0 ? string.Empty : "|" + width.ToString(CultureInfo.InvariantCulture)
            + (height == 0 ? string.Empty : "x" + height.ToString(CultureInfo.InvariantCulture));
        var span = image.Span;
        var end = image.IsWiki ? span.End - 2 : FindAltEnd(document, span);
        if (end < span.ContentStart) return null;
        // Un wikilink no tiene alt independiente: su etiqueta es el destino y nunca se sustituye.
        var label = image.IsWiki ? image.Alt : alt.Replace("\r", " ", StringComparison.Ordinal).Replace('\n', ' ')
            .Replace("\\", "\\\\", StringComparison.Ordinal).Replace("[", "\\[", StringComparison.Ordinal).Replace("]", "\\]", StringComparison.Ordinal)
            .Replace("|", "\\|", StringComparison.Ordinal);
        if (document.GetText(span.ContentStart, end - span.ContentStart) == label + suffix) return MdSelection.Caret(span.Start);
        using (document.RunUpdate()) document.Replace(span.ContentStart, end - span.ContentStart, label + suffix);
        return MdSelection.Caret(span.Start);
    }

    private static string UnescapeAlt(string text)
    {
        var result = new System.Text.StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\\' && i + 1 < text.Length && text[i + 1] is '\\' or '[' or ']' or '|') i++;
            result.Append(text[i]);
        }
        return result.ToString();
    }

    private static int FindAltEnd(TextDocument document, MdSpan span)
    {
        for (var i = span.ContentStart; i < span.End; i++)
        {
            if (document.GetCharAt(i) == '\\') { i++; continue; }
            if (document.GetCharAt(i) == ']') return i;
        }
        return -1;
    }
}
