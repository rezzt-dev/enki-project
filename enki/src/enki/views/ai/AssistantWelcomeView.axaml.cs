using System;
using Avalonia.Controls;

namespace enki.Views;

/// <summary>Bienvenida de un chat vacío. La sección coloca su compositor en <see cref="Slot"/> mientras el chat
/// está vacío y le dice el alto de la vista; en el panel el hueco queda vacío.</summary>
public partial class AssistantWelcomeView : UserControl
{
    private double _viewportHeight;

    public AssistantWelcomeView()
    {
        InitializeComponent();
        ComposerSlot.SizeChanged += (_, _) => CentreSlot();
        WelcomeHeader.SizeChanged += (_, _) => CentreSlot();
    }

    /// <summary>Alto de la vista en la que hay que centrar el compositor; sin él, las tres partes van seguidas.</summary>
    public double ViewportHeight
    {
        get => _viewportHeight;
        set
        {
            _viewportHeight = value;
            CentreSlot();
        }
    }

    // La marca es lo único decorativo de la cabecera: se aparta cuando con ella el compositor no se vería entero sin
    // desplazar. Se cuenta como si estuviera puesta, o al quitarla volvería a caber y oscilaría.
    private void FitHeader(double top, double slot)
    {
        var mark = WelcomeMark.Height + WelcomeMark.Margin.Top + WelcomeMark.Margin.Bottom + WelcomeHeader.Spacing;
        var header = WelcomeHeader.DesiredSize.Height + (Classes.Contains("cramped") ? mark : 0);
        Classes.Set("cramped", top + header + slot > _viewportHeight);
    }

    // El compositor va al centro de la vista quepan o no las sugerencias debajo: si no caben, se desplazan. La
    // cabecera solo lo baja cuando ella misma no cabe encima. Igualar el alto de cabecera y sugerencias, como
    // antes, lo descentraba en cuanto las sugerencias (la mayor de las dos) no cabían por duplicado.
    private void CentreSlot()
    {
        if (_viewportHeight <= 0) return;
        var margin = WelcomeLayout.Margin;
        var slot = ComposerSlot.DesiredSize.Height;
        FitHeader(margin.Top, slot);
        var above = Math.Max(0, (_viewportHeight - slot) / 2 - margin.Top);
        var header = Math.Max(WelcomeHeader.DesiredSize.Height, above);
        WelcomeLayout.RowDefinitions[0].MinHeight = above;
        // Completa el alto de la vista, o el centrado vertical del conjunto volvería a mover el compositor.
        WelcomeLayout.RowDefinitions[2].MinHeight =
            Math.Max(0, _viewportHeight - margin.Top - margin.Bottom - slot - header);
    }

    /// <summary>Hueco entre la cabecera y las sugerencias donde la sección centra el compositor.</summary>
    public Decorator Slot => ComposerSlot;
}
