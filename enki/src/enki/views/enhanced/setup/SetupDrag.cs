using Avalonia.Controls;
using Avalonia.Input;

namespace enki.Views;

/// <summary>Las pantallas de primer arranque no tienen franja de la que arrastrar la ventana: lo hace su
/// fondo, y solo cuando la pulsación cae en él y no en un control.</summary>
internal static class SetupDrag
{
    public static void Begin(Control screen, object? background, PointerPressedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, background)) return;
        if (!e.GetCurrentPoint(screen).Properties.IsLeftButtonPressed) return;
        (TopLevel.GetTopLevel(screen) as Window)?.BeginMoveDrag(e);
    }
}
