using System;
using System.Collections.Generic;
using System.Linq;
using AvaloniaEdit.Document;

namespace enki.Views.Editor.Markdown;

public enum MdTableAction
{
    RowAbove, RowBelow, DeleteRow, RowUp, RowDown,
    ColumnLeft, ColumnRight, DeleteColumn, ColumnPrevious, ColumnNext,
    AlignLeft, AlignCenter, AlignRight, Format
}

/// <summary>Operaciones estructurales sobre la tabla real del documento. Conservan el contenido de las
/// celdas, los escapes y los finales de línea; cada operación pertenece a una sola acción de deshacer.</summary>
public static class MarkdownTableEditing
{
    public static MdTableRow? At(TextDocument document, int offset)
    {
        var text = document.Text;
        return MarkdownTableParser.Scan(text, MarkdownLineParser.ComputeFences(text))
            .TryGetValue(document.GetLineByOffset(offset).LineNumber, out var row) ? row : null;
    }

    public static int ColumnAt(TextDocument document, int offset)
    {
        var line = document.GetLineByOffset(offset);
        var cells = MarkdownTableParser.SplitCells(document.GetText(line), line.Offset);
        var column = cells.FindIndex(c => offset <= c.End);
        return column >= 0 ? column : Math.Max(0, cells.Count - 1);
    }

    public static MdSelection Insert(TextDocument document, MdSelection selection, int rows, int columns, string heading)
    {
        rows = Math.Clamp(rows, 1, 50);
        columns = Math.Clamp(columns, 1, 20);
        var newline = MarkdownEditing.LineDelimiter(document, document.GetLineByOffset(selection.Start));
        var grid = new List<List<string>>
        {
            Enumerable.Range(1, columns).Select(i => heading + " " + i.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList(),
            Enumerable.Repeat("---", columns).ToList()
        };
        for (var i = 0; i < rows; i++) grid.Add(EmptyRow(columns));
        return InsertBlock(document, selection, string.Join(newline, grid.Select(RowText)), newline);
    }

    public static MdSelection? FromTabSeparated(TextDocument document, MdSelection selection)
    {
        if (selection.Length == 0) return null;
        var text = document.GetText(selection.Start, selection.Length);
        if (!text.Contains('\t')) return null;
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n').Split('\n');
        if (lines.Length > 51) return null;
        // Las celdas multilínea entrecomilladas necesitan un importador: no se interpretan a medias.
        if (lines.Any(l => l.Contains('"'))) return null;
        var grid = lines.Select(l => l.Split('\t').Select(c => c.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("|", "\\|", StringComparison.Ordinal)).ToList()).ToList();
        var count = grid.Max(r => r.Count);
        if (count > 20) return null;
        foreach (var row in grid) while (row.Count < count) row.Add(string.Empty);
        grid.Insert(1, Enumerable.Repeat("---", count).ToList());
        var newline = MarkdownEditing.LineDelimiter(document, document.GetLineByOffset(selection.Start));
        return InsertBlock(document, selection, string.Join(newline, grid.Select(RowText)), newline);
    }

    public static MdSelection? Edit(TextDocument document, int offset, MdTableAction action)
    {
        if (At(document, offset) is not { } current) return null;
        var table = current.Table;
        var first = document.GetLineByNumber(table.StartLine);
        var last = document.GetLineByNumber(table.EndLine);
        var newline = MarkdownEditing.LineDelimiter(document, first);
        var grid = new List<List<string>>();
        for (var number = table.StartLine; number <= table.EndLine; number++)
        {
            var line = document.GetLineByNumber(number);
            var cells = MarkdownTableParser.SplitCells(document.GetText(line), line.Offset);
            var row = cells.Select(c => document.GetText(c.Start, c.Length)).ToList();
            while (row.Count < table.ColumnCount) row.Add(number == table.DelimiterLine ? "---" : string.Empty);
            grid.Add(row);
        }
        var column = ColumnAt(document, offset);
        var rowIndex = current.LineNumber - table.StartLine;
        var targetRow = rowIndex;
        var targetColumn = column;
        switch (action)
        {
            case MdTableAction.RowAbove:
            case MdTableAction.RowBelow:
                targetRow = rowIndex < 2 ? 2 : rowIndex + (action == MdTableAction.RowBelow ? 1 : 0);
                grid.Insert(targetRow, EmptyRow(table.ColumnCount));
                break;
            case MdTableAction.DeleteRow:
                if (rowIndex < 2) return null;
                grid.RemoveAt(rowIndex);
                targetRow = Math.Min(rowIndex, grid.Count - 1);
                break;
            case MdTableAction.RowUp:
            case MdTableAction.RowDown:
                var otherRow = rowIndex + (action == MdTableAction.RowUp ? -1 : 1);
                if (rowIndex < 2 || otherRow < 2 || otherRow >= grid.Count) return null;
                (grid[rowIndex], grid[otherRow]) = (grid[otherRow], grid[rowIndex]);
                targetRow = otherRow;
                break;
            case MdTableAction.ColumnLeft:
            case MdTableAction.ColumnRight:
                targetColumn = column + (action == MdTableAction.ColumnRight ? 1 : 0);
                for (var i = 0; i < grid.Count; i++) grid[i].Insert(targetColumn, i == 1 ? "---" : string.Empty);
                break;
            case MdTableAction.DeleteColumn:
                if (table.ColumnCount <= 1) return null;
                foreach (var row in grid) row.RemoveAt(column);
                targetColumn = Math.Min(column, grid[0].Count - 1);
                break;
            case MdTableAction.ColumnPrevious:
            case MdTableAction.ColumnNext:
                var otherColumn = column + (action == MdTableAction.ColumnPrevious ? -1 : 1);
                if (otherColumn < 0 || otherColumn >= table.ColumnCount) return null;
                foreach (var row in grid) (row[column], row[otherColumn]) = (row[otherColumn], row[column]);
                targetColumn = otherColumn;
                break;
            case MdTableAction.AlignLeft: grid[1][column] = ":---"; break;
            case MdTableAction.AlignCenter: grid[1][column] = ":---:"; break;
            case MdTableAction.AlignRight: grid[1][column] = "---:"; break;
            case MdTableAction.Format: break;
            default: return null;
        }
        var widths = action == MdTableAction.Format
            ? Enumerable.Range(0, grid[0].Count).Select(c => Math.Min(120, grid.Max(r => r[c].Length))).ToArray()
            : null;
        var replacement = string.Join(newline, grid.Select(r => widths is null ? RowText(r)
            : RowText(r.Select((cell, c) => cell.PadRight(Math.Max(cell.Length, widths[c]))).ToList())));
        if (document.GetText(first.Offset, last.EndOffset - first.Offset) != replacement)
            using (document.RunUpdate()) document.Replace(first.Offset, last.EndOffset - first.Offset, replacement);
        var destination = document.GetLineByNumber(table.StartLine + targetRow);
        var destinationCells = MarkdownTableParser.SplitCells(document.GetText(destination), destination.Offset);
        var cell = destinationCells[targetColumn];
        return new MdSelection(cell.Start, cell.Length);
    }

    private static List<string> EmptyRow(int columns) => Enumerable.Repeat(string.Empty, columns).ToList();
    private static string RowText(List<string> row) => "| " + string.Join(" | ", row) + " |";

    private static MdSelection InsertBlock(TextDocument document, MdSelection selection, string body, string newline)
    {
        var first = document.GetLineByOffset(selection.Start);
        var last = document.GetLineByOffset(selection.End);
        var prefix = selection.Start > first.Offset ? newline : string.Empty;
        var suffix = selection.End < last.EndOffset ? newline : string.Empty;
        using (document.RunUpdate()) document.Replace(selection.Start, selection.Length, prefix + body + suffix);
        return MdSelection.Caret(selection.Start + prefix.Length + 2);
    }
}
