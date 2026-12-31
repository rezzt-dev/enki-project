using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using enki.Controls;

namespace enki.Views;

/// <summary>Navegador de Notas de la mejorada. Hereda la vista completa —selección, renombrado, arrastre,
/// menús y editor— y recoloca las piezas de la portada: una cabecera de una fila, los filtros plegados tras
/// su botón, la sesión con las carpetas y dos paneles a ras separados por una línea.</summary>
public sealed class EnhancedFullNotesView : FullNotesView
{
    private const double FolderColumnWidth = 220;
    private const double CardMinWidth = 200;
    private const double CardSpacing = 12;

    public EnhancedFullNotesView()
    {
        ComposeHeader();
        ComposeFolders();
        ComposeCards();
    }

    private void ComposeHeader()
    {
        var header = new StackPanel();
        header.Children.Add(new EnhancedNotesHeader());

        Detach(TagRow);
        TagRow.Margin = new Thickness(16, 8, 16, 0);
        // Sin etiquetas, la fila no ocupa sitio.
        TagRow.Bind(IsVisibleProperty, new Binding("IsEmpty") { Converter = BoolConverters.Not });
        header.Children.Add(TagRow);

        // Las vistas guardadas y «Limpiar filtros» pasan dentro del panel de filtros, que abre la cabecera.
        Detach(QueryActions);
        QueryActions.Children.RemoveAt(0);
        foreach (var action in QueryActions.Children) action.ClearValue(HeightProperty);
        QueryFields.Children.Insert(1, QueryActions);
        // Más anchos: «Propiedad de fecha (opcional)» se cortaba.
        foreach (var fields in QueryFields.Children.OfType<WrapPanel>())
            if (!double.IsNaN(fields.ItemWidth)) fields.ItemWidth = 224;
        Detach(QueryPanel);
        QueryPanel.Margin = new Thickness(16, 8, 16, 8);
        QueryPanel.Classes.Remove("calendar-popover");
        QueryPanel.Classes.Add("sheet");
        QueryPanel.ClearValue(Border.PaddingProperty);
        // En la ventana mínima el panel se desplaza: no puede quedarse con toda la altura.
        var scroller = new ScrollViewer { MaxHeight = 280, Content = QueryPanel };
        // Cerrado el panel, el desplazador tampoco ocupa sitio.
        scroller.Bind(IsVisibleProperty, new Binding("IsQueryPanelOpen"));
        header.Children.Add(scroller);

        Detach(BrowserBody);
        Browsing.Children.Clear();
        Browsing.RowDefinitions = new RowDefinitions("Auto,*");
        Browsing.Children.Add(header);
        Grid.SetRow(BrowserBody, 1);
        BrowserBody.Margin = default;
        Browsing.Children.Add(BrowserBody);
    }

    // La sesión va con las carpetas, que son las suyas.
    private void ComposeFolders()
    {
        BrowserBody.ColumnDefinitions[0].Width = new GridLength(FolderColumnWidth);

        FolderPanel.Classes.Remove("panel-frame");
        OnCanvas(FolderPanel);
        FolderPanel.Padding = new Thickness(8);

        var sessions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 8) };
        var combo = (ComboBox)SessionPicker.Children[0];
        var pin = (Button)SessionPicker.Children[1];
        SessionPicker.Children.Clear();
        combo.ClearValue(HeightProperty);
        combo.MinWidth = 0;
        combo.HorizontalAlignment = HorizontalAlignment.Stretch;
        pin.ClearValue(WidthProperty);
        pin.ClearValue(HeightProperty);
        Grid.SetColumn(pin, 1);
        sessions.Children.Add(combo);
        sessions.Children.Add(pin);

        Detach(Pinned);
        var top = new StackPanel { Children = { sessions, Pinned } };
        FolderColumn.Children.Add(top);

        // «Carpetas» con su botón de crear al lado, en vez del botón a todo el ancho.
        var heading = new EnhancedFoldersHeading();
        Grid.SetRow(heading, 1);
        FolderHeading.IsVisible = false;
        NewFolderButton.IsVisible = false;
        FolderColumn.Children.Add(heading);
    }

    private void ComposeCards()
    {
        OnCanvas(BrowserPanel);
        BrowserPanel.BorderThickness = default;
        FolderLabel.Margin = new Thickness(16, 12, 16, 0);
        BrowserList.Margin = new Thickness(16, 12, 16, 16);
        BrowserList.ItemsPanel = new FuncTemplate<Panel?>(() => new AdaptiveWrapPanel
        {
            MinItemWidth = CardMinWidth,
            MaxColumns = 12,
            ColumnSpacing = CardSpacing,
            RowSpacing = CardSpacing,
        });

        BrowserArea.Children.Remove(EmptyNotice);
        BrowserArea.Children.Remove(LockedNotice);
        BrowserArea.Children.Add(new EnhancedNotesStates());
    }

    // Sin fondo propio: va sobre el lienzo. El recurso del XAML hay que soltarlo, no basta con pisarlo.
    private static void OnCanvas(Border panel)
    {
        BindingOperations.GetBindingExpressionBase(panel, Border.BackgroundProperty)?.Dispose();
        panel.Background = null;
    }

    private static void Detach(Control control) => ((Panel)control.Parent!).Children.Remove(control);
}
