using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace enki.ViewModels;

public enum ContentToolAction
{
    InsertTable, ConvertToTable, ApplyImage, OriginalImageSize,
    Underline, Upper, Lower, Title, ClearFormatting,
    TextLeft, TextCenter, TextRight, TextJustify,
    TableRowAbove, TableRowBelow, TableDeleteRow, TableRowUp, TableRowDown,
    TableColumnLeft, TableColumnRight, TableDeleteColumn, TableColumnPrevious, TableColumnNext,
    TableAlignLeft, TableAlignCenter, TableAlignRight, TableFormat
}

/// <summary>Estado transitorio de los formularios de contenido de una pestaña. La vista conserva las
/// selecciones y aplica operaciones al TextDocument existente; no hay otro almacén de contenido.</summary>
public sealed partial class EditorContentToolsViewModel : ObservableObject
{
    [ObservableProperty] private bool _isTableOpen;
    [ObservableProperty] private bool _isImageOpen;
    [ObservableProperty] private int _tableRows = 2;
    [ObservableProperty] private int _tableColumns = 3;
    [ObservableProperty] private bool _hasTable;
    [ObservableProperty] private bool _canDeleteRow;
    [ObservableProperty] private bool _canMoveRowUp;
    [ObservableProperty] private bool _canMoveRowDown;
    [ObservableProperty] private bool _canMoveColumnLeft;
    [ObservableProperty] private bool _canMoveColumnRight;
    [ObservableProperty] private bool _canConvertSelection;
    [ObservableProperty] private bool _canDeleteColumn;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditAlt))]
    [NotifyPropertyChangedFor(nameof(CanSetHeight))]
    private bool _hasImage;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditAlt))]
    private bool _isWikiImage;
    [ObservableProperty] private string _imageAlt = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSetHeight))]
    private int _imageWidth;
    [ObservableProperty] private int _imageHeight;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string _status = string.Empty;

    public bool CanEditAlt => HasImage && !IsWikiImage;
    public bool CanSetHeight => HasImage && ImageWidth > 0;
    public bool HasStatus => Status.Length > 0;
    public event Action<ContentToolAction>? OperationRequested;

    [RelayCommand]
    private void Execute(ContentToolAction action) => OperationRequested?.Invoke(action);
}
