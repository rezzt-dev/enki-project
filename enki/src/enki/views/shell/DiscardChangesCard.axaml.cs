using System;
using Avalonia.Controls;

namespace enki.Views;

/// <summary>La pregunta que hace <see cref="Controls.ModalOverlayHost"/> antes de que Escape descarte un
/// formulario con cambios.</summary>
public partial class DiscardChangesCard : Border
{
    public DiscardChangesCard() => InitializeComponent();

    // Sin esto los estilos de «Border.modal-card» no la alcanzan y sale sin fondo.
    protected override Type StyleKeyOverride => typeof(Border);
}
