using System;
using Avalonia.Controls;

namespace enki.Views;

/// <summary>Carpeta vacía con poco alto: si la tarjeta «..» y el aviso no caben apilados, marca el contenido del
/// desplazamiento con la clase <c>cramped</c> y los estilos de la vista los compactan. El contenido lleva la clase
/// <c>empty</c> mientras la carpeta está vacía.</summary>
internal static class CrampedEmptyFolder
{
    public static void Watch(ScrollViewer scroll, Func<bool> enabled)
    {
        // Alto que pedía la disposición apilada, con su relleno: compactada ya no se puede medir y tiene otro
        // relleno, así que sin recordarlo oscilaría.
        var stacked = 0.0;
        // LayoutUpdated es el único aviso de que el contenido pide otro alto sin haber cambiado el suyo.
        scroll.LayoutUpdated += (_, _) =>
        {
            if (scroll.Content is not Control content || scroll.Bounds.Height <= 0) return;
            if (!enabled() || !content.Classes.Contains("empty"))
            {
                Set(scroll, content, false);
                return;
            }

            if (!content.Classes.Contains("cramped"))
            {
                var needed = content.DesiredSize.Height + scroll.Padding.Top + scroll.Padding.Bottom;
                if (needed <= scroll.Bounds.Height) return;
                stacked = needed;
                Set(scroll, content, true);
            }
            else if (scroll.Bounds.Height >= stacked) Set(scroll, content, false);
        };
    }

    // También en el desplazamiento, para que la vista pueda recortar su relleno.
    private static void Set(ScrollViewer scroll, Control content, bool cramped)
    {
        content.Classes.Set("cramped", cramped);
        scroll.Classes.Set("cramped", cramped);
    }
}
