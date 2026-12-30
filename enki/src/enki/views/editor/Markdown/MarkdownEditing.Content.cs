using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AvaloniaEdit.Document;

namespace enki.Views.Editor.Markdown;

public enum MdTextCase { Upper, Lower, Title }

public static partial class MarkdownEditing
{
    public static MdSelection ChangeCase(TextDocument document, MdSelection selection, MdTextCase mode, CultureInfo culture)
    {
        var target = selection.Length > 0 ? selection : WordAt(document, selection.Start);
        var text = document.GetText(target.Start, target.Length);
        var replacement = mode switch
        {
            MdTextCase.Upper => text.ToUpper(culture),
            MdTextCase.Lower => text.ToLower(culture),
            _ => culture.TextInfo.ToTitleCase(text.ToLower(culture))
        };
        if (text != replacement)
            using (document.RunUpdate()) document.Replace(target.Start, target.Length, replacement);
        return new(target.Start, replacement.Length);
    }

    public static MdSelection ToggleUnderline(TextDocument document, MdSelection selection)
    {
        var target = selection.Length > 0 ? selection : WordAt(document, selection.Start);
        if (selection.Length == 0)
        {
            var line = document.GetLineByOffset(selection.Start);
            var model = MarkdownLineParser.Parse(document.GetText(line), line.Offset, default);
            target = FindHtmlPair(model.HtmlTags, selection.Start, "u") ?? target;
        }
        using var update = document.RunUpdate();
        if (target.Length >= 7 && document.GetText(target.Start, 3) == "<u>" && document.GetText(target.End - 4, 4) == "</u>")
        {
            document.Remove(target.End - 4, 4);
            document.Remove(target.Start, 3);
            return new(target.Start, target.Length - 7);
        }
        if (target.Start >= 3 && target.End + 4 <= document.TextLength && document.GetText(target.Start - 3, 3) == "<u>"
            && document.GetText(target.End, 4) == "</u>")
        {
            document.Remove(target.End, 4);
            document.Remove(target.Start - 3, 3);
            return new(target.Start - 3, target.Length);
        }
        return Wrap(document, target, "<u>", "</u>");
    }

    /// <summary>Retira únicamente marcas de formato conocidas y completas; mantiene enlaces, imágenes,
    /// HTML desconocido, código cercado y todo lo que quede fuera de la selección.</summary>
    public static MdSelection ClearInlineFormatting(TextDocument document, MdSelection selection)
    {
        var fences = MarkdownLineParser.ComputeFences(document.Text);
        var target = selection;
        if (target.Length == 0)
        {
            var line = document.GetLineByOffset(target.Start);
            var model = MarkdownLineParser.Parse(document.GetText(line), line.Offset, fences.GetValueOrDefault(line.LineNumber));
            var enclosing = model.Spans.Where(s => IsInlineFormat(s.Kind) && s.Start <= target.Start && s.End >= target.End)
                .OrderByDescending(s => s.End - s.Start).FirstOrDefault();
            target = enclosing is null ? FindHtmlPair(model.HtmlTags, target.Start) ?? WordAt(document, target.Start)
                : new(enclosing.Start, enclosing.End - enclosing.Start);
        }
        var (first, last) = LineRange(document, target);
        var frontMatterEnd = FrontMatterEnd(document);
        var ranges = new List<(int Start, int End)>();
        var tags = new Dictionary<string, Stack<HtmlTagToken>>(StringComparer.Ordinal);
        for (var number = first.LineNumber; number <= last.LineNumber; number++)
        {
            var fence = fences.GetValueOrDefault(number);
            if (fence.IsCode || number <= frontMatterEnd) continue;
            var line = document.GetLineByNumber(number);
            var model = MarkdownLineParser.Parse(document.GetText(line), line.Offset, fence);
            foreach (var span in model.Spans)
            {
                if (!IsInlineFormat(span.Kind) || span.Start < target.Start || span.End > target.End) continue;
                if (span.ContentStart > span.Start) ranges.Add((span.Start, span.ContentStart));
                if (span.End > span.ContentEnd) ranges.Add((span.ContentEnd, span.End));
            }
            foreach (var tag in model.HtmlTags)
            {
                if (tag.Start < target.Start || tag.End > target.End || tag.Name is not ("b" or "strong" or "i" or "em" or "u" or "ins" or "s" or "strike" or "del" or "mark" or "code")) continue;
                if (!tags.TryGetValue(tag.Name, out var stack)) tags[tag.Name] = stack = new();
                if (tag.Kind == HtmlTagKind.Open) stack.Push(tag);
                else if (tag.Kind == HtmlTagKind.Close && stack.TryPop(out var open))
                {
                    ranges.Add((open.Start, open.End));
                    ranges.Add((tag.Start, tag.End));
                }
            }
        }
        var merged = new List<(int Start, int End)>();
        foreach (var range in ranges.OrderBy(r => r.Start))
        {
            if (merged.Count > 0 && range.Start <= merged[^1].End)
                merged[^1] = (merged[^1].Start, Math.Max(range.End, merged[^1].End));
            else merged.Add(range);
        }
        using (document.RunUpdate())
            for (var i = merged.Count - 1; i >= 0; i--) document.Remove(merged[i].Start, merged[i].End - merged[i].Start);
        return new(target.Start, target.Length - merged.Sum(r => r.End - r.Start));
    }

    public static MdSelection AlignBlock(TextDocument document, MdSelection selection, MdAlign alignment)
    {
        var (first, last) = LineRange(document, selection);
        if (IsFrontMatter(document, first.LineNumber)) return selection;
        var newline = LineDelimiter(document, first);
        var start = first.Offset;
        var end = last.EndOffset;
        var opening = "<div align=\"" + MarkdownHtmlParser.CssValue(alignment) + "\">";
        var previous = first.PreviousLine;
        var next = last.NextLine;
        if (previous is not null && next is not null && document.GetText(next).Trim() == "</div>"
            && IsOwnAlignment(document.GetText(previous).Trim()))
        {
            var oldLength = previous.Length;
            using (document.RunUpdate()) document.Replace(previous.Offset, oldLength, opening);
            return new(start + opening.Length - oldLength, end - start);
        }
        // No envolver cercas de código ni el YAML: la alineación no es una operación sobre su sintaxis.
        var fences = MarkdownLineParser.ComputeFences(document.Text);
        if (Enumerable.Range(first.LineNumber, last.LineNumber - first.LineNumber + 1)
            .Any(n => fences.TryGetValue(n, out var fence) && fence.IsCode)) return selection;
        using (document.RunUpdate())
        {
            document.Insert(end, newline + "</div>");
            document.Insert(start, opening + newline);
        }
        return new(start + opening.Length + newline.Length, end - start);
    }

    private static MdSelection? FindHtmlPair(IReadOnlyList<HtmlTagToken> tokens, int offset, string? onlyTag = null)
    {
        var stacks = new Dictionary<string, Stack<HtmlTagToken>>(StringComparer.Ordinal);
        MdSelection? found = null;
        foreach (var tag in tokens)
        {
            if (onlyTag is not null ? tag.Name != onlyTag
                : tag.Name is not ("b" or "strong" or "i" or "em" or "u" or "ins" or "s" or "strike" or "del" or "mark" or "code")) continue;
            if (!stacks.TryGetValue(tag.Name, out var stack)) stacks[tag.Name] = stack = new();
            if (tag.Kind == HtmlTagKind.Open) stack.Push(tag);
            else if (tag.Kind == HtmlTagKind.Close && stack.TryPop(out var open)
                && open.End <= offset && tag.Start >= offset)
            {
                var range = new MdSelection(open.Start, tag.End - open.Start);
                if (found is null || range.Length > found.Value.Length) found = range;
            }
        }
        return found;
    }

    private static bool IsFrontMatter(TextDocument document, int number) => number <= FrontMatterEnd(document);

    private static int FrontMatterEnd(TextDocument document)
    {
        if (document.GetText(document.GetLineByNumber(1)).Trim() != "---") return 0;
        for (var n = 2; n <= document.LineCount; n++)
            if (document.GetText(document.GetLineByNumber(n)).Trim() is "---" or "...") return n;
        return document.LineCount;
    }

    private static bool IsOwnAlignment(string text) =>
        text is "<div align=\"left\">" or "<div align=\"center\">" or "<div align=\"right\">" or "<div align=\"justify\">";

    private static bool IsInlineFormat(MdSpanKind kind) => kind is MdSpanKind.Bold or MdSpanKind.Italic or MdSpanKind.BoldItalic
        or MdSpanKind.Strikethrough or MdSpanKind.Highlight or MdSpanKind.InlineCode;
}
