namespace enki.Views;

/// <summary>Editor de habilidades de la mejorada: guardar es la acción llena de la pantalla.</summary>
public sealed class EnhancedSkillEditorView : SkillEditorView
{
    public EnhancedSkillEditorView() => SaveButton.Classes.Replace(["pill-primary"]);
}
