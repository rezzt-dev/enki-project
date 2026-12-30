using System.Linq;
using Avalonia;
using Avalonia.Controls;
using enki.Services;

namespace enki.Views;

/// <summary>La shell de la mejorada. Hereda todo el comportamiento de la predeterminada —secciones, panel del
/// asistente, desplazamiento y foco— y cambia el marco: otra barra lateral y la franja superior.</summary>
public sealed class EnhancedShellView : ShellView
{
    private readonly EnhancedTopStrip _strip = new();

    public EnhancedShellView()
    {
        var root = (Grid)Content!;
        var sidebarSlot = (Border)root.Children[0];
        var content = (Grid)root.Children[1];
        var sidebar = new EnhancedSidebar();

        // El selector de almacén es el mismo control, con su desplegable.
        var vault = VaultSwitcherRow;
        ((Panel)vault.Parent!).Children.Remove(vault);
        sidebar.VaultHost.Children.Add(vault);
        var trigger = (Button)vault.Children[0];
        trigger.Margin = default;
        // Sin antetítulo: el nombre del almacén basta.
        ((StackPanel)((Grid)trigger.Content!).Children[1]).Children[0].IsVisible = false;

        sidebarSlot.Child = sidebar;
        BrandIcon = sidebar.BrandIcon;
        NavScroll = sidebar.NavScroll;
        DragsWindow(sidebar.BrandRow);

        content.Children[0] = _strip;
        DragsWindow(_strip.DragArea);

        // Sin textura de grano sobre el contenido.
        foreach (var grain in ((Grid)content.Children[1]).Children.OfType<Border>().ToList()) grain.IsVisible = false;
    }

    public override Control? SearchAnchor => _strip.CommandField;

    public override void ReserveTitleActions(double width) => _strip.Padding = new Thickness(0, 0, width, 0);
}
