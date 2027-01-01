using Avalonia.Controls;
using Avalonia.Data;

namespace enki.Views;

/// <summary>Los dos gestos con los que las variantes mejoradas recolocan las piezas de la vista que heredan.</summary>
internal static class EnhancedLayout
{
    public static void Detach(Control control) => ((Panel)control.Parent!).Children.Remove(control);

    /// <summary>Pone <paramref name="page"/> donde estaba la página de la vista heredada; sus diálogos siguen
    /// detrás, en el mismo panel.</summary>
    public static void Replace(Control old, Control page)
    {
        var parent = (Panel)old.Parent!;
        var index = parent.Children.IndexOf(old);
        parent.Children.RemoveAt(index);
        parent.Children.Insert(index, page);
    }

    /// <summary>Marca la cabecera como estrecha o muy estrecha, para que los estilos escondan lo que sobra.</summary>
    public static void FollowWidth(Border bar, double narrow, double tight) => bar.SizeChanged += (_, e) =>
    {
        bar.Classes.Set("narrow", e.NewSize.Width < narrow);
        bar.Classes.Set("tight", e.NewSize.Width < tight);
    };

    /// <summary>Panel sin fondo ni borde propios, sobre el lienzo. Los recursos del XAML son valores locales:
    /// hay que soltarlos para que manden los estilos, no basta con pisarlos.</summary>
    public static void OnCanvas(Border panel)
    {
        Release(panel, Border.BackgroundProperty);
        Release(panel, Border.BorderBrushProperty);
    }

    /// <summary>Suelta un valor local, sea fijo o de un recurso, para que mande el estilo.</summary>
    public static void Release(Control control, Avalonia.AvaloniaProperty property)
    {
        BindingOperations.GetBindingExpressionBase(control, property)?.Dispose();
        control.ClearValue(property);
    }
}
