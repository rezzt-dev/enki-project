using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.LogicalTree;
using enki.Controls;
using static enki.Views.EnhancedLayout;

namespace enki.Views;

/// <summary>Explorador de Habilidades de la mejorada. Hereda la vista completa —selección, renombrado,
/// arrastre, menús, detalle y editor— y recoloca las piezas con el mismo patrón que Archivos.</summary>
public sealed class EnhancedSkillsBrowserView : SkillsBrowserView
{
    private const double FolderColumnWidth = 220;
    private const double CardMinWidth = 200;
    private const double CardSpacing = 12;

    protected override bool CompactsEmptyFolder => false;

    public EnhancedSkillsBrowserView()
    {
        ComposeHeader();
        ComposeFolders();
        ComposeGrid();
        ComposeEditor();
    }

    private void ComposeHeader()
    {
        var header = new StackPanel();
        header.Children.Add(new EnhancedSkillsHeader());

        Detach(TagRow);
        TagRow.Margin = new Thickness(16, 8, 16, 0);
        // Sin etiquetas, la fila no ocupa sitio.
        TagRow.Bind(IsVisibleProperty, new Binding("IsEmpty") { Converter = BoolConverters.Not });
        header.Children.Add(TagRow);

        Browsing.Children.Remove(HeaderBlock);
        Browsing.Children.Remove(ToolbarBlock);
        Browsing.Children.Remove(DropHint);
        Browsing.RowDefinitions = new RowDefinitions("Auto,*");
        Browsing.Children.Insert(0, header);
        Grid.SetRow(BrowserBody, 1);
        BrowserBody.Margin = default;
    }

    private void ComposeFolders()
    {
        BrowserBody.ColumnDefinitions[0].Width = new GridLength(FolderColumnWidth);

        FolderPanel.Classes.Remove("panel-frame");
        OnCanvas(FolderPanel);
        FolderPanel.Padding = new Thickness(8);

        FolderColumn.Children.Remove(NewFolderButton);
        FolderColumn.Children.Add(new EnhancedSkillsHeading());
    }

    private void ComposeGrid()
    {
        OnCanvas(SkillsGridBorder);
        SkillsGridBorder.Classes.Add("on-canvas");

        // El aire va en la lista y no en el desplazador: con relleno, mide más ancho del que luego coloca y
        // la última fila se quedaba fuera.
        SkillsItemsControl.FindLogicalAncestorOfType<ScrollViewer>()!.Padding = default;
        SkillsItemsControl.Margin = new Thickness(16, 12, 16, 16);
        SkillsItemsControl.ItemsPanel = new FuncTemplate<Panel?>(() => new AdaptiveWrapPanel
        {
            MinItemWidth = CardMinWidth,
            MaxColumns = 8,
            ColumnSpacing = CardSpacing,
            RowSpacing = CardSpacing,
        });

        var area = (Panel)EmptyNotice.Parent!;
        foreach (var notice in new Control[] { EmptyNotice, SearchEmptyNotice })
            area.Children.Remove(notice);
        var states = new EnhancedSkillsStates();
        area.Children.Add(states);
        // La carpeta vacía no va con los demás estados: ocupa el hueco bajo la tarjeta «..».
        var folderEmpty = states.FindControl<EmptyState>("FolderEmpty")!;
        Detach(folderEmpty);
        FolderEmptySlot.Child = folderEmpty;
    }

    private void ComposeEditor()
    {
        EditorBar.Margin = new Thickness(16, 12);
        EditorFrame.Classes.Remove("card");
        EditorFrame.Margin = new Thickness(16, 0, 16, 16);
        EditorFrame.Padding = default;
    }
}
