using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.LogicalTree;
using enki.Localization;
using Material.Icons;
using Material.Icons.Avalonia;

namespace enki.Views;

/// <summary>Franja derecha de la mejorada: los mismos botones y órdenes que la predeterminada, con iconos de
/// barra, los botones de ventana en grupo aparte y sus propios desplegables.</summary>
public sealed class EnhancedTitleBarView : TitleBarView
{
    private const double BarIcon = 16;

    public EnhancedTitleBarView()
    {
        // Botones de 28 centrados en la franja de 44 y separados 2.
        TitleActions.Margin = new Thickness(0, 8, 8, 0);
        MinimizeButton.Margin = new Thickness(16, 0, 1, 0);

        // Solo los de los botones: los desplegables llevan sus propios tamaños.
        var buttons = TitleActions.Children.OfType<Button>()
            .Concat(TitleActions.Children.OfType<Grid>().SelectMany(grid => grid.Children.OfType<Button>()));
        foreach (var icon in buttons.SelectMany(button => button.GetLogicalDescendants().OfType<MaterialIcon>()))
            icon.Width = icon.Height = BarIcon;
        // Los de ventana solo tenían la ayuda emergente: también se nombran para el lector de pantalla.
        var windowButtons = TitleActions.Children.OfType<Button>().ToList();
        string[] names = ["Shell_MinimizeTooltip", "Shell_MaximizeRestoreTooltip", "Common_Close"];
        for (var i = 0; i < names.Length; i++)
            windowButtons[i].Bind(AutomationProperties.NameProperty,
                (BindingBase)new TrExtension(names[i]).ProvideValue(null!));

        // La franja ya tiene su campo «Buscar o ejecutar» con lupa: este abre la búsqueda en los datos.
        if (GlobalSearchTrigger.Content is MaterialIcon search) search.Kind = MaterialIconKind.TextBoxSearchOutline;

        Replace(CommandPalettePopup, new EnhancedCommandPalette());
        Replace(QuickSwitcherPopup, new EnhancedQuickSwitcher());
        Replace(GlobalSearchPopup, new EnhancedGlobalSearch());
        NotificationsPopup.Child = new EnhancedNotificationsPanel();
        RemindersPopup.Child = new EnhancedRemindersPanel();
        InboxPopup.Child = new EnhancedCapturePopup();
        Replace(WebClipPopup, new EnhancedWebClipPanel());
    }

    /// <summary>Los cuatro desplegables que se abren desde «Buscar o ejecutar» o con atajo salen bajo ese
    /// campo.</summary>
    public override void AnchorSearch(Control? anchor)
    {
        foreach (var popup in new[] { CommandPalettePopup, QuickSwitcherPopup, GlobalSearchPopup, WebClipPopup })
        {
            popup.PlacementTarget = anchor ?? GlobalSearchTrigger;
            popup.Placement = anchor is null ? PlacementMode.BottomEdgeAlignedRight : PlacementMode.Bottom;
            popup.VerticalOffset = anchor is null ? 4 : 0;
        }
    }

    // El ancho y el alto los pone la hoja (ver Border.shell-palette), no el emergente.
    private static void Replace(Popup popup, Control content)
    {
        popup.Width = double.NaN;
        popup.MaxHeight = double.PositiveInfinity;
        popup.Child = content;
    }
}
