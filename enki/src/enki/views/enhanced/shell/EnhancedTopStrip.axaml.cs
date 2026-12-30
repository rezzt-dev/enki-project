using Avalonia.Controls;
using enki.Services;

namespace enki.Views;

/// <summary>Franja superior de la mejorada (ver <c>EnhancedTopStrip.axaml</c>).</summary>
public partial class EnhancedTopStrip : UserControl
{
    public EnhancedTopStrip()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) =>
        {
            ShortcutRegistry.Changed += ShowShortcut;
            ShowShortcut();
        };
        DetachedFromVisualTree += (_, _) => ShortcutRegistry.Changed -= ShowShortcut;
    }

    // El atajo real, que el usuario puede haber cambiado.
    private void ShowShortcut() => ShortcutText.Text = ShortcutRegistry.GetGestureDisplay(ShortcutIds.CommandPalette);
}
