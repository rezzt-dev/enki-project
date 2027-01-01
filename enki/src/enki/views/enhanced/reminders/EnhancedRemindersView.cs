namespace enki.Views;

/// <summary>Recordatorios de la mejorada. Hereda los diálogos y los atajos; la página es una lista con el
/// margen de 64 px.</summary>
public sealed class EnhancedRemindersView : RemindersView
{
    public EnhancedRemindersView() => EnhancedLayout.Replace(Page, new EnhancedRemindersPage());
}
