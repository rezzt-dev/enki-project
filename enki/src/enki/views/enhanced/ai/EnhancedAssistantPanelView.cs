using System.Linq;
using Avalonia.Controls;
using Avalonia.LogicalTree;

namespace enki.Views;

/// <summary>El panel lateral del Asistente de la mejorada: los mismos controles que la sección, con los ajustes
/// del chat en el recuadro y sin la fila que ocupaban bajo la cabecera.</summary>
public sealed class EnhancedAssistantPanelView : AssistantPanelView
{
    public EnhancedAssistantPanelView()
    {
        EnhancedAssistant.AddStyles(this);

        var rows = (Grid)((Border)Content!).Child!;
        var settingsBar = rows.Children.OfType<Border>().Single(border => border.Child is WrapPanel);
        var settings = ((WrapPanel)settingsBar.Child!).Children.ToList();
        rows.Children.Remove(settingsBar);

        var composer = rows.Children.OfType<AssistantComposerView>().Single();
        EnhancedAssistant.ComposeComposer(composer, settings);

        var body = rows.Children.OfType<Grid>().Single(grid => Grid.GetRow(grid) == 2);
        EnhancedAssistant.ComposeTranscript(body.Children.OfType<AssistantTranscriptView>().Single());
        EnhancedAssistant.AsPanelTitle(body.GetLogicalDescendants().OfType<TextBlock>()
            .First(text => text.Classes.Contains("eyebrow")));
    }
}
