using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Las pestañas de la mejorada: contiguas sobre una franja del tono de los paneles, con la elegida
/// del color del lienzo para que se una a lo que tiene debajo. Selección, cierre y reordenación son los de la
/// base; el aspecto está en <c>styles/Enhanced.axaml</c>.</summary>
public sealed class EnhancedEditorTabStripView : EditorTabStripView
{
    public EnhancedEditorTabStripView()
    {
        var grid = (Grid)TabStripBar.Child!;
        var scroll = (ScrollViewer)grid.Children[0];
        // Se desplaza con la rueda y sola hasta la elegida; la barra pisaba el borde de las pestañas.
        scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        var row = (StackPanel)scroll.Content!;
        row.Margin = default;
        row.Spacing = 4;
        var tabs = row.Children.OfType<ItemsControl>().Single();
        tabs.ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Orientation = Orientation.Horizontal });
        tabs.ItemTemplate = new FuncDataTemplate<EditorViewModel>((_, _) =>
        {
            var tab = new EnhancedEditorTab();
            AttachTabGesture(tab.FindControl<Border>("Tab")!);
            return tab;
        });
        ((Button)grid.Children[1]).Margin = new Thickness(0, 0, 8, 0);

        // La línea de la franja va detrás de las pestañas: la elegida la tapa y el resto la deja ver.
        TabStripBar.BorderThickness = default;
        TabStripBar.Child = null;
        var strip = new Panel();
        strip.Classes.Add("tab-strip");
        var line = new Border();
        line.Classes.Add("tab-strip-line");
        strip.Children.Add(line);
        strip.Children.Add(grid);
        TabStripBar.Child = strip;
    }
}
