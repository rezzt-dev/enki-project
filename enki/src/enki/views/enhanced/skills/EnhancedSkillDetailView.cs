using Avalonia;
using Avalonia.Controls;

namespace enki.Views;

/// <summary>Detalle de una habilidad en la mejorada: a la vista quedan editar, usar con el asistente y ver el
/// código; el resto de acciones va en «⋯», para que el contenido conserve el alto.</summary>
public sealed class EnhancedSkillDetailView : SkillDetailView
{
    public EnhancedSkillDetailView()
    {
        DetailHeader.Padding = new Thickness(16, 12);
        DetailFooter.Padding = new Thickness(16, 8);

        var kept = new Control[] { EditButton, UseButton };
        FooterActions.Children.Clear();
        FooterActions.Children.AddRange(kept);
        FooterActions.Children.Add(new EnhancedSkillActions { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
        DetailSourceToggle.ClearValue(HeightProperty);
    }
}
