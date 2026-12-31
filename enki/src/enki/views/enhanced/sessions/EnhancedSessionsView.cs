using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using enki.Controls;
using static enki.Views.EnhancedLayout;

namespace enki.Views;

/// <summary>Sesiones de la mejorada. Hereda la vista completa —lista, renombrado, grafo y diálogos— y recoloca
/// las piezas: cabecera de una fila, el grafo a sangre y sus controles agrupados en las franjas de arriba y
/// abajo, que no lo tapan; el fondo del grafo continúa bajo la de arriba. El dibujo del grafo no cambia.</summary>
public sealed class EnhancedSessionsView : SessionsView
{
    public EnhancedSessionsView()
    {
        ComposeHeader();
        ComposeList();
        ComposeGraph();
    }

    private void ComposeHeader()
    {
        Browsing.Children.Remove(HeaderBlock);
        Browsing.RowDefinitions = new RowDefinitions("Auto,*");
        Browsing.Children.Insert(0, new EnhancedSessionsHeader());
        Grid.SetRow(BrowserBody, 1);
        BrowserBody.Margin = default;

        var area = (Panel)EmptyNotice.Parent!;
        area.Children.Remove(EmptyNotice);
        area.Children.Insert(0, new EnhancedSessionsStates());
    }

    private void ComposeList()
    {
        OnCanvas(SessionListPanel);
        SessionListPanel.ClearValue(Border.BorderThicknessProperty);
        SessionListPanel.ClearValue(Border.PaddingProperty);
        SessionListPanel.Classes.Add("session-panel");

        SessionColumn.RowDefinitions = new RowDefinitions("*,Auto,Auto");
        var footnote = new EnhancedSessionsFootnote();
        Grid.SetRow(footnote, 2);
        SessionColumn.Children.Add(footnote);
    }

    private void ComposeGraph()
    {
        GraphHostPanel.ClearValue(Border.BorderThicknessProperty);
        GraphHostPanel.Classes.Add("graph-frame");

        // El fondo del grafo sigue por detrás de la barra de controles, que queda flotando sobre él.
        ((Panel)GraphToolbar.Parent!).Children.Insert(0, new GraphBackdropStrip(GraphContentHost));
        GraphToolbar.Margin = new Thickness(12, 8);
        Cluster(GraphActions);
        Cluster(GraphCamera);
        GraphStatusBar.ClearValue(Border.BorderThicknessProperty);
        // A 980 px la ayuda no cabe en una línea: pasa a dos en vez de cortarse.
        GraphHint.TextWrapping = TextWrapping.Wrap;
        GraphHint.TextTrimming = TextTrimming.None;

        GraphFilterTrigger.Classes.Remove("link-mode-toggle");
        GraphFilterTrigger.Classes.Add("ghost");
        GraphFilterTrigger.Classes.Add("graph-filter");
    }

    // Los controles de cada esquina, juntos en una pieza que se distingue del lienzo.
    private static void Cluster(Control controls)
    {
        var parent = (Panel)controls.Parent!;
        var index = parent.Children.IndexOf(controls);
        parent.Children.RemoveAt(index);
        var cluster = new Border { Child = controls };
        cluster.Classes.Add("graph-controls");
        Grid.SetColumn(cluster, Grid.GetColumn(controls));
        parent.Children.Insert(index, cluster);
    }
}
