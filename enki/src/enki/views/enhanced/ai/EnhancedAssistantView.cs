using System.Linq;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.LogicalTree;

namespace enki.Views;

/// <summary>La sección Asistente de la mejorada. Hereda la vista completa —historial, renombrado, atajos y el
/// hueco del compositor— y recoloca las piezas: cabecera de una fila y los ajustes del chat en el recuadro.</summary>
public sealed class EnhancedAssistantView : AssistantView
{
    protected override bool CentresWelcomeComposer => false;

    public EnhancedAssistantView()
    {
        EnhancedAssistant.AddStyles(this);

        // Cabecera: el título y lo que se hace con la conversación entera.
        var body = (Grid)DockedComposerHost.Parent!;
        var conversation = (Grid)body.Parent!;
        var header = (Border)conversation.Children[0];
        header.ClearValue(Layoutable.MinHeightProperty);
        header.ClearValue(Decorator.PaddingProperty);
        header.Classes.Add("section-header");
        var bar = (Grid)header.Child!;
        var chips = bar.Children.OfType<WrapPanel>().Single();
        var settings = chips.Children.ToList();
        bar.Children.Remove(chips);
        bar.RowDefinitions = new RowDefinitions("*");
        bar.RowSpacing = 0;
        foreach (var button in bar.GetLogicalDescendants().OfType<Button>())
        {
            button.ClearValue(Layoutable.WidthProperty);
            button.ClearValue(Layoutable.HeightProperty);
        }

        // El compositor no está todavía en su hueco: lo mueve la vista heredada según el chat.
        EnhancedAssistant.ComposeComposer(Composer, settings);
        EnhancedAssistant.ComposeWelcome(Welcome);
        EnhancedAssistant.ComposeTranscript(body.Children.OfType<AssistantTranscriptView>().Single());

        HistoryPanel.Width = 256;
        var historyHeader = HistoryPanel.Children.OfType<Border>().First(border => border.Height == 58);
        historyHeader.Height = 48;
        EnhancedAssistant.AsPanelTitle(((Grid)historyHeader.Child!).Children.OfType<TextBlock>().First());
        HistoryRail.Children.OfType<Border>().First(border => border.Height == 58).Height = 48;
        // La cuenta y el plan pasan a otra línea en vez de cortarse.
        foreach (var account in ProviderPicker.FindLogicalAncestorOfType<StackPanel>()!.GetLogicalDescendants().OfType<TextBlock>())
        {
            account.TextTrimming = TextTrimming.None;
            account.TextWrapping = TextWrapping.Wrap;
        }
        // La tarjeta de «Nuevo agente» del estante, con tono en vez de contorno.
        EnhancedAssistant.AddStyles(HistoryPanel.Children.OfType<Border>().Select(border => border.Child).OfType<AssistantAgentShelf>().Single());
    }
}
