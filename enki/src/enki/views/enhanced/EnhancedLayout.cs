using Avalonia.Controls;
using Avalonia.Data;

namespace enki.Views;

/// <summary>Los dos gestos con los que las variantes mejoradas recolocan las piezas de la vista que heredan.</summary>
internal static class EnhancedLayout
{
    public static void Detach(Control control) => ((Panel)control.Parent!).Children.Remove(control);

    /// <summary>Panel sin fondo ni borde propios, sobre el lienzo. Los recursos del XAML son valores locales:
    /// hay que soltarlos para que manden los estilos, no basta con pisarlos.</summary>
    public static void OnCanvas(Border panel)
    {
        Release(panel, Border.BackgroundProperty);
        Release(panel, Border.BorderBrushProperty);
    }

    private static void Release(Border panel, Avalonia.AvaloniaProperty property)
    {
        BindingOperations.GetBindingExpressionBase(panel, property)?.Dispose();
        panel.ClearValue(property);
    }
}
