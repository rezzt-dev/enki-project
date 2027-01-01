namespace enki.Views;

/// <summary>Papelera de la mejorada. Hereda los diálogos y los atajos; cada elemento es una fila con la fecha
/// y su tipo en el margen.</summary>
public sealed class EnhancedTrashView : TrashView
{
    public EnhancedTrashView() => EnhancedLayout.Replace(Page, new EnhancedTrashPage());
}
