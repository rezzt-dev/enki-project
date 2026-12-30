using Avalonia.Controls;
using Avalonia.Input;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Agentes en la barra de conversaciones. Solo mecánica de vista: pulsar una fila empieza un chat con su
/// agente (los botones de la fila y el menú contextual tienen sus propios comandos).</summary>
public partial class AssistantAgentShelf : UserControl
{
    public AssistantAgentShelf() => InitializeComponent();

    private void AgentRow_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control { DataContext: AiAgentItemViewModel item } control) return;
        if (!e.GetCurrentPoint(control).Properties.IsLeftButtonPressed) return;
        (DataContext as AssistantViewModel)?.StartChatWithAgentCommand.Execute(item);
    }
}
