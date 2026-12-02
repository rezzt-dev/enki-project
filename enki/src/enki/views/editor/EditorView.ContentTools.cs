using System;
using Avalonia.Controls;
using AvaloniaEdit.Document;
using enki.Localization;
using enki.ViewModels;
using enki.Views.Editor.Markdown;

namespace enki.Views;

/// <summary>Conecta los formularios contextuales con el documento activo y sus operaciones deshacibles.</summary>
public partial class EditorView
{
    private TextDocument? _imageToolDocument;
    private string? _imageToolText;
    private int _imageToolOffset;

    private void OnTableToolsClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_boundVm is not { IsClosed: false, IsEditorReadOnly: false } vm) return;
        vm.ContentTools.IsImageOpen = false;
        vm.ContentTools.IsTableOpen = !vm.ContentTools.IsTableOpen;
    }

    private void OnImageToolsClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_boundVm is not { IsClosed: false, IsEditorReadOnly: false } vm) return;
        vm.ContentTools.IsTableOpen = false;
        vm.ContentTools.IsImageOpen = !vm.ContentTools.IsImageOpen;
    }

    private void OnContentToolsOpening(object? sender, EventArgs e)
    {
        if (_boundVm is not { } vm) return;
        var tools = vm.ContentTools;
        tools.Status = string.Empty;
        var table = MarkdownTableEditing.At(Editor.Document, Editor.CaretOffset);
        tools.HasTable = table is not null;
        tools.CanDeleteRow = table is { Kind: MdTableRowKind.Body };
        tools.CanDeleteColumn = table is { Table.ColumnCount: > 1 };
        tools.CanMoveRowUp = table is { Kind: MdTableRowKind.Body } up && up.LineNumber > up.Table.DelimiterLine + 1;
        tools.CanMoveRowDown = table is { Kind: MdTableRowKind.Body } down && down.LineNumber < down.Table.EndLine;
        var column = MarkdownTableEditing.ColumnAt(Editor.Document, Editor.CaretOffset);
        tools.CanMoveColumnLeft = table is not null && column > 0;
        tools.CanMoveColumnRight = table is { } current && column < current.Table.ColumnCount - 1;
        tools.CanConvertSelection = Editor.SelectedText.Contains('\t');
        var image = MarkdownImageEditing.At(Editor.Document, Editor.CaretOffset);
        tools.HasImage = image is not null;
        tools.IsWikiImage = image?.IsWiki ?? false;
        tools.ImageAlt = image?.Alt ?? string.Empty;
        tools.ImageWidth = image?.Span.ImageWidth ?? 0;
        tools.ImageHeight = image?.Span.ImageHeight ?? 0;
        _imageToolDocument = Editor.Document;
        _imageToolText = Editor.Document.Text;
        _imageToolOffset = Editor.CaretOffset;
    }

    private void OnContentOperationRequested(ContentToolAction action)
    {
        if (_disposed || Editor.IsReadOnly || _boundVm is not { IsClosed: false, IsEditorReadOnly: false } vm) return;
        var tools = vm.ContentTools;
        tools.Status = string.Empty;
        MdSelection? result = null;
        var document = Editor.Document;
        var selection = CurrentSelection();
        if (action is ContentToolAction.ApplyImage or ContentToolAction.OriginalImageSize)
        {
            if (!ReferenceEquals(document, _imageToolDocument) || document.Text != _imageToolText)
            {
                tools.Status = LocalizationService.Instance["Editor_Content_Changed"];
                return;
            }
            result = MarkdownImageEditing.SetProperties(document, _imageToolOffset, tools.ImageAlt,
                action == ContentToolAction.OriginalImageSize ? 0 : tools.ImageWidth,
                action == ContentToolAction.OriginalImageSize ? 0 : tools.ImageHeight);
        }
        else if (action.ToString().StartsWith("Table", StringComparison.Ordinal)
            && Enum.TryParse<MdTableAction>(action.ToString()[5..], out var tableAction))
        {
            result = MarkdownTableEditing.Edit(document, Editor.CaretOffset, tableAction);
        }
        else
        {
            result = action switch
            {
                ContentToolAction.InsertTable => MarkdownTableEditing.Insert(document, selection, tools.TableRows, tools.TableColumns,
                    LocalizationService.Instance["Editor_Content_Column"]),
                ContentToolAction.ConvertToTable => MarkdownTableEditing.FromTabSeparated(document, selection),
                ContentToolAction.Underline => MarkdownEditing.ToggleUnderline(document, selection),
                ContentToolAction.Upper => MarkdownEditing.ChangeCase(document, selection, MdTextCase.Upper, LocalizationService.Instance.CurrentCulture),
                ContentToolAction.Lower => MarkdownEditing.ChangeCase(document, selection, MdTextCase.Lower, LocalizationService.Instance.CurrentCulture),
                ContentToolAction.Title => MarkdownEditing.ChangeCase(document, selection, MdTextCase.Title, LocalizationService.Instance.CurrentCulture),
                ContentToolAction.ClearFormatting => MarkdownEditing.ClearInlineFormatting(document, selection),
                ContentToolAction.TextLeft => MarkdownEditing.AlignBlock(document, selection, MdAlign.Left),
                ContentToolAction.TextCenter => MarkdownEditing.AlignBlock(document, selection, MdAlign.Center),
                ContentToolAction.TextRight => MarkdownEditing.AlignBlock(document, selection, MdAlign.Right),
                ContentToolAction.TextJustify => MarkdownEditing.AlignBlock(document, selection, MdAlign.Justify),
                _ => null
            };
        }
        if (result is not { } changed)
        {
            tools.Status = LocalizationService.Instance[action == ContentToolAction.ConvertToTable
                ? "Editor_Content_TsvHint" : "Editor_Content_NoContext"];
            return;
        }
        TextToolsButton.Flyout?.Hide();
        tools.IsTableOpen = false;
        tools.IsImageOpen = false;
        _imageToolText = null;
        _imageToolDocument = null;
        RecomputeFences();
        Apply(changed);
        OnCaretOrSelectionChanged();
    }
}
