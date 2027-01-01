namespace enki.Views;

/// <summary>Hábitos de la mejorada. Hereda los diálogos; cada hábito es una fila con hoy marcado en el
/// margen.</summary>
public sealed class EnhancedHabitsView : HabitsView
{
    public EnhancedHabitsView() => EnhancedLayout.Replace(Page, new EnhancedHabitsPage());
}
