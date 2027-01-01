using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using enki.Controls;
using static enki.Views.EnhancedLayout;

namespace enki.Views;

/// <summary>Explorador de Archivos de la mejorada. Hereda la vista completa —selección, renombrado, arrastre,
/// menús y previsualización— y recoloca las piezas: cabecera de una fila, la sesión con las carpetas, el orden
/// junto a la miga de pan y tarjetas que se reparten el ancho.</summary>
public sealed class EnhancedFilesBrowserView : FilesBrowserView
{
    private const double FolderColumnWidth = 220;
    private const double CardMinWidth = 144;
    private const double CardSpacing = 12;

    protected override bool CompactsEmptyFolder => false;

    public EnhancedFilesBrowserView()
    {
        ComposeHeader();
        ComposeFolders();
        ComposeGrid();
    }

    private void ComposeHeader()
    {
        var header = new EnhancedFilesHeader();

        Detach(KindPicker);
        Compact(KindPicker);
        header.KindSlot.Child = KindPicker;

        Detach(SortPicker);
        Compact(SortPicker);
        BreadcrumbRow.ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto");
        BreadcrumbRow.Margin = new Thickness(16, 8, 16, 0);
        Grid.SetColumn(SortPicker, 2);
        BreadcrumbRow.Children.Add(SortPicker);

        Detach(SessionPicker);
        Browsing.Children.Remove(HeaderBlock);
        Browsing.Children.Remove(ToolbarBlock);
        Browsing.RowDefinitions = new RowDefinitions("Auto,*");
        Browsing.Children.Insert(0, header);
        Grid.SetRow(BrowserBody, 1);
        BrowserBody.Margin = default;
    }

    // La sesión va con las carpetas, que son las suyas.
    private void ComposeFolders()
    {
        BrowserBody.ColumnDefinitions[0].Width = new GridLength(FolderColumnWidth);

        FolderPanel.Classes.Remove("panel-frame");
        OnCanvas(FolderPanel);
        FolderPanel.Padding = new Thickness(8);

        var heading = new EnhancedFilesHeading();
        Compact(SessionPicker);
        SessionPicker.Margin = default;
        SessionPicker.HorizontalAlignment = HorizontalAlignment.Stretch;
        heading.SessionSlot.Child = SessionPicker;
        FolderColumn.Children.Remove(NewFolderButton);
        FolderColumn.Children.Add(heading);
    }

    private void ComposeGrid()
    {
        // Sin fondo; el borde queda transparente y solo se ve al arrastrar algo encima.
        OnCanvas(BrowserPanel);
        BrowserPanel.Classes.Add("on-canvas");

        BrowserList.Margin = new Thickness(16, 12, 16, 16);
        BrowserList.ItemsPanel = new FuncTemplate<Panel?>(() => new AdaptiveWrapPanel
        {
            MinItemWidth = CardMinWidth,
            MaxColumns = 12,
            ColumnSpacing = CardSpacing,
            RowSpacing = CardSpacing,
        });

        var area = (Panel)EmptyNotice.Parent!;
        foreach (var notice in new Control[] { EmptyNotice, SearchEmptyNotice, LockedNotice })
            area.Children.Remove(notice);
        var states = new EnhancedFilesStates();
        area.Children.Add(states);
        // La carpeta vacía no va con los demás estados: ocupa el hueco bajo la tarjeta «..».
        var folderEmpty = states.FindControl<EmptyState>("FolderEmpty")!;
        Detach(folderEmpty);
        FolderEmptySlot.Child = folderEmpty;
    }

    // Los desplegables toman el alto común de la mejorada en vez del suyo.
    private static void Compact(ComboBox combo)
    {
        combo.ClearValue(HeightProperty);
        combo.MinWidth = 0;
    }
}
