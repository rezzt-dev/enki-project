using Avalonia;
using Avalonia.Controls;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Cabecera de una fila de Notas en la interfaz mejorada. Según su ancho —que se estrecha con el
/// panel del asistente abierto— los botones secundarios se quedan en icono.</summary>
public partial class EnhancedNotesHeader : UserControl
{
    private const double NarrowWidth = 860;
    private const double TightWidth = 560;

    public EnhancedNotesHeader()
    {
        InitializeComponent();
        Bar.SizeChanged += (_, e) =>
        {
            Bar.Classes.Set("narrow", e.NewSize.Width < NarrowWidth);
            Bar.Classes.Set("tight", e.NewSize.Width < TightWidth);
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // El recortador web vive en el shell y el menú no alcanza la ventana con un enlace de la vista.
        WebClipItem.Command = (TopLevel.GetTopLevel(this)?.DataContext as MainWindowViewModel)?.WebClip.ShowCommand;
    }
}
