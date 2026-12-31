using Avalonia;
using Avalonia.Controls;

namespace enki.Views;

/// <summary>Gestor de etiquetas de la mejorada. Hereda la tabla y sus diálogos, con la cabecera de una fila y
/// las filas a ras, sin recuadro alrededor.</summary>
public sealed class EnhancedTagManagerView : TagManagerView
{
    public EnhancedTagManagerView()
    {
        Page.Children.Remove(HeaderBlock);
        Page.Children.Remove(SearchRow);
        Page.RowDefinitions = new RowDefinitions("Auto,*");
        Page.Margin = default;
        Page.MaxWidth = double.PositiveInfinity;
        Page.Children.Insert(0, new EnhancedTagsHeader());

        Grid.SetRow(TableFrame, 1);
        TableFrame.BorderThickness = default;
        TableFrame.CornerRadius = default;

        var list = (Panel)EmptyNotice.Parent!;
        list.Children.Remove(EmptyNotice);
        list.Children.Remove(NoResultsNotice);
        list.Children.Add(new EnhancedTagsStates());
    }
}
