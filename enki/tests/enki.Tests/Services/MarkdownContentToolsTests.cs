using System;
using System.Globalization;
using AvaloniaEdit.Document;
using enki.Views.Editor.Markdown;
using Xunit;

namespace enki.Tests.Services;

public sealed class MarkdownContentToolsTests
{
    private const string Table = "| Nombre | Valor |\r\n| :--- | ---: |\r\n| uno \\| dos | 12 |\r\n| tres | 34 |";

    [Theory]
    [InlineData(MdTableAction.RowAbove)]
    [InlineData(MdTableAction.RowBelow)]
    [InlineData(MdTableAction.DeleteRow)]
    [InlineData(MdTableAction.RowUp)]
    [InlineData(MdTableAction.RowDown)]
    [InlineData(MdTableAction.ColumnLeft)]
    [InlineData(MdTableAction.ColumnRight)]
    [InlineData(MdTableAction.DeleteColumn)]
    [InlineData(MdTableAction.ColumnPrevious)]
    [InlineData(MdTableAction.ColumnNext)]
    [InlineData(MdTableAction.AlignLeft)]
    [InlineData(MdTableAction.AlignCenter)]
    [InlineData(MdTableAction.AlignRight)]
    [InlineData(MdTableAction.Format)]
    public void TableOperations_PreserveOuterTextAndUndoInOneStep(MdTableAction action)
    {
        var original = "Antes\r\n\r\n" + Table + "\r\n\r\nDespués ñ";
        var document = new TextDocument(original);
        var offset = original.IndexOf(action is MdTableAction.RowUp ? "tres" : "uno", StringComparison.Ordinal);
        if (action == MdTableAction.ColumnPrevious) offset = original.IndexOf("12", StringComparison.Ordinal);
        var result = MarkdownTableEditing.Edit(document, offset, action);
        Assert.NotNull(result);
        Assert.StartsWith("Antes\r\n\r\n", document.Text);
        Assert.EndsWith("\r\n\r\nDespués ñ", document.Text);
        Assert.DoesNotContain("\n", document.Text.Replace("\r\n", "", StringComparison.Ordinal));
        Assert.NotNull(MarkdownTableEditing.At(document, result!.Value.Start));
        document.UndoStack.Undo();
        Assert.Equal(original, document.Text);
        Assert.False(document.UndoStack.CanUndo);
    }

    [Fact]
    public void MovingColumns_AlsoMovesTheirAlignmentAndEscapedCells()
    {
        var document = new TextDocument(Table);
        MarkdownTableEditing.Edit(document, Table.IndexOf("uno", StringComparison.Ordinal), MdTableAction.ColumnNext);
        Assert.Contains("| Valor | Nombre |", document.Text);
        Assert.Contains("| ---: | :--- |", document.Text);
        Assert.Contains("| 12 | uno \\| dos |", document.Text);
    }

    [Fact]
    public void StructuralEdits_NormalizeRaggedRowsWithoutDiscardingExtraCells()
    {
        var document = new TextDocument("| a | b |\n| --- | --- |\n| x | y | z |\n| q |");
        MarkdownTableEditing.Edit(document, 3, MdTableAction.Format);
        Assert.Contains("z", document.Text);
        Assert.Equal(3, MarkdownTableEditing.At(document, 3)!.Value.Table.ColumnCount);
    }

    [Fact]
    public void ProtectedStructures_DoNotDeleteHeadersLastColumnsOrCodeExamples()
    {
        var document = new TextDocument("| a |\n| --- |\n| b |");
        Assert.Null(MarkdownTableEditing.Edit(document, 2, MdTableAction.DeleteRow));
        Assert.Null(MarkdownTableEditing.Edit(document, 2, MdTableAction.DeleteColumn));
        Assert.False(document.UndoStack.CanUndo);
        var code = new TextDocument("```md\n" + Table + "\n```");
        Assert.Null(MarkdownTableEditing.At(code, 10));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void TableBuilder_InsertsTheRequestedDimensionsAndPreservesLineEndings(string newline)
    {
        var document = new TextDocument("Antes" + newline + newline + "Fin");
        var selection = MarkdownTableEditing.Insert(document, MdSelection.Caret(5 + newline.Length), 3, 4, "Columna");
        var table = MarkdownTableEditing.At(document, selection.Start)!.Value.Table;
        Assert.Equal(4, table.ColumnCount);
        Assert.Equal(3, table.BodyRowCount);
        Assert.Contains("Columna 4", document.Text);
        document.UndoStack.Undo();
        Assert.Equal("Antes" + newline + newline + "Fin", document.Text);
    }

    [Fact]
    public void TabSeparatedSelection_ConvertsWithoutLosingPipesOrEmptyCells()
    {
        const string input = "Nombre\tValor\r\nuno|dos\t\r\ntres\t4";
        var document = new TextDocument(input);
        var result = MarkdownTableEditing.FromTabSeparated(document, new(0, input.Length));
        Assert.NotNull(result);
        Assert.Contains("uno\\|dos", document.Text);
        Assert.Equal(2, MarkdownTableEditing.At(document, result!.Value.Start)!.Value.Table.BodyRowCount);
        document.UndoStack.Undo();
        Assert.Equal(input, document.Text);
        Assert.Null(MarkdownTableEditing.FromTabSeparated(new TextDocument("\"a\nb\"\tc"), new(0, 7)));
    }

    [Fact]
    public void TabSeparatedSelection_EscapesBackslashesBeforeLiteralPipes()
    {
        const string input = "Nombre\tValor\na\\|b\t12";
        var document = new TextDocument(input);
        var selection = MarkdownTableEditing.FromTabSeparated(document, new(0, input.Length));
        Assert.NotNull(selection);
        Assert.Contains(@"a\\\|b", document.Text);
        Assert.Equal(2, MarkdownTableEditing.At(document, selection!.Value.Start)!.Value.Table.ColumnCount);
        document.UndoStack.Undo();
        Assert.Equal(input, document.Text);
    }

    [Fact]
    public void ImageProperties_PreserveTargetTitleAndOtherText_AndAreIdempotent()
    {
        const string input = "Antes ![a\\]b](imagenes/foto%20ñ.png \"Título\") después";
        var document = new TextDocument(input);
        var image = MarkdownImageEditing.At(document, 10)!;
        Assert.Equal("a]b", image.Alt);
        MarkdownImageEditing.SetProperties(document, 10, image.Alt, 320, 200);
        Assert.Equal("Antes ![a\\]b|320x200](imagenes/foto%20ñ.png \"Título\") después", document.Text);
        var changed = document.Text;
        image = MarkdownImageEditing.At(document, 10)!;
        MarkdownImageEditing.SetProperties(document, 10, image.Alt, 320, 200);
        Assert.Equal(changed, document.Text);
        document.UndoStack.Undo();
        Assert.Equal(input, document.Text);
    }

    [Fact]
    public void ImageWiki_ResizingNeverChangesTheTarget_AndOriginalRemovesOnlyDimensions()
    {
        var document = new TextDocument("![[fotos/árbol.png|200x100]]");
        MarkdownImageEditing.SetProperties(document, 5, "NO CAMBIAR", 640, 0);
        Assert.Equal("![[fotos/árbol.png|640]]", document.Text);
        MarkdownImageEditing.SetProperties(document, 5, "", 0, 0);
        Assert.Equal("![[fotos/árbol.png]]", document.Text);
    }

    [Fact]
    public void ImageAlt_CanContainBracketsAndDimensionLikeText()
    {
        var document = new TextDocument("![alt](foto.png)");
        MarkdownImageEditing.SetProperties(document, 3, "[a]|100", 0, 0);
        var image = MarkdownImageEditing.At(document, 3)!;
        Assert.Equal("[a]|100", image.Alt);
        Assert.Equal(0, image.Span.ImageWidth);
        Assert.Null(MarkdownImageEditing.At(new TextDocument("`![a](x.png)`"), 4));
        Assert.Null(MarkdownImageEditing.At(new TextDocument("![PDF](x.pdf)"), 3));
    }

    [Fact]
    public void Underline_TogglesWithoutStackingAndUsesOneUndoStep()
    {
        var document = new TextDocument("Un año");
        var result = MarkdownEditing.ToggleUnderline(document, new(3, 3));
        Assert.Equal("Un <u>año</u>", document.Text);
        result = MarkdownEditing.ToggleUnderline(document, result);
        Assert.Equal("Un año", document.Text);
        document.UndoStack.Undo();
        Assert.Equal("Un <u>año</u>", document.Text);
        Assert.Equal("año", document.GetText(result.Start + 3, 3));
    }

    [Fact]
    public void UnderlineAndClearFormatting_RecognizeTheWholeSpanAtTheCaret()
    {
        var document = new TextDocument("<u>varias palabras</u>");
        MarkdownEditing.ToggleUnderline(document, MdSelection.Caret(6));
        Assert.Equal("varias palabras", document.Text);
        document.UndoStack.Undo();
        MarkdownEditing.ClearInlineFormatting(document, MdSelection.Caret(6));
        Assert.Equal("varias palabras", document.Text);
        var partial = new TextDocument("**palabra**");
        MarkdownEditing.ClearInlineFormatting(partial, new(3, 3));
        Assert.Equal("**palabra**", partial.Text);
        Assert.False(partial.UndoStack.CanUndo);
    }

    [Fact]
    public void TextCase_UsesTheRequestedCultureAndKeepsSelection()
    {
        var document = new TextDocument("niño y año");
        var result = MarkdownEditing.ChangeCase(document, new(0, document.TextLength), MdTextCase.Upper, CultureInfo.GetCultureInfo("es-ES"));
        Assert.Equal("NIÑO Y AÑO", document.Text);
        Assert.Equal(document.TextLength, result.Length);
        document.UndoStack.Undo();
        Assert.Equal("niño y año", document.Text);
        var turkish = new TextDocument("istanbul");
        MarkdownEditing.ChangeCase(turkish, MdSelection.Caret(3), MdTextCase.Upper, CultureInfo.GetCultureInfo("tr-TR"));
        Assert.Equal("İSTANBUL", turkish.Text);
    }

    [Fact]
    public void ClearFormatting_KeepsLinksImagesUnknownHtmlAndFencedCode()
    {
        const string input = "**negrita** _cursiva_ ~~tachado~~ ==luz== `código` <u>subrayado</u> [enlace](url) ![alt](foto.png) <custom>x</custom>\n```\n**literal**\n```";
        var document = new TextDocument(input);
        MarkdownEditing.ClearInlineFormatting(document, new(0, input.Length));
        Assert.Equal("negrita cursiva tachado luz código subrayado [enlace](url) ![alt](foto.png) <custom>x</custom>\n```\n**literal**\n```", document.Text);
        document.UndoStack.Undo();
        Assert.Equal(input, document.Text);
    }

    [Fact]
    public void ClearFormatting_LeavesUnknownYamlValuesAndCommentsIntact()
    {
        const string metadata = "---\n# **comentario**\nunknown: \"**valor**\"\n---\n";
        var document = new TextDocument(metadata + "**Texto**");
        MarkdownEditing.ClearInlineFormatting(document, new(0, document.TextLength));
        Assert.Equal(metadata + "Texto", document.Text);
        document.UndoStack.Undo();
        Assert.Equal(metadata + "**Texto**", document.Text);
    }

    [Fact]
    public void AlignBlock_ReusesItsOwnWrapperAndDoesNotTouchYamlOrCode()
    {
        var document = new TextDocument("Texto\r\nOtro");
        var selection = MarkdownEditing.AlignBlock(document, new(0, document.TextLength), MdAlign.Center);
        Assert.Equal("<div align=\"center\">\r\nTexto\r\nOtro\r\n</div>", document.Text);
        MarkdownEditing.AlignBlock(document, selection, MdAlign.Right);
        Assert.Equal("<div align=\"right\">\r\nTexto\r\nOtro\r\n</div>", document.Text);
        var yaml = new TextDocument("---\ntags: [a]\n---\nTexto");
        MarkdownEditing.AlignBlock(yaml, MdSelection.Caret(5), MdAlign.Center);
        Assert.False(yaml.UndoStack.CanUndo);
        var code = new TextDocument("```\ntexto\n```");
        MarkdownEditing.AlignBlock(code, MdSelection.Caret(7), MdAlign.Center);
        Assert.False(code.UndoStack.CanUndo);
    }
}
