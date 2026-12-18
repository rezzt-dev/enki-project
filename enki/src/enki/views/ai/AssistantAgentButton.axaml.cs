using Avalonia.Controls;

namespace enki.Views;

/// <summary>Selector de agente de la cabecera del asistente. Sin lógica propia: todo vive en
/// <see cref="ViewModels.AssistantViewModel"/> (parcial <c>.Agents</c>).</summary>
public partial class AssistantAgentButton : UserControl
{
    public AssistantAgentButton() => InitializeComponent();
}
