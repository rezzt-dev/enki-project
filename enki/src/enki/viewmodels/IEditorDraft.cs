using System.Text.Json;

namespace enki.ViewModels;

/// <summary>Un formulario que Escape puede cerrar: permite pedir confirmación antes de perder lo escrito
/// (<see cref="Controls.ModalOverlayHost.Draft"/>). «Cancelar» sigue descartando sin preguntar.</summary>
public interface IEditorDraft
{
    /// <summary>Si lo que hay en el formulario difiere de lo que tenía al abrirse.</summary>
    bool HasUnsavedChanges { get; }

    /// <summary>Cierra el desplegable propio que esté abierto (un selector de fecha); Escape cierra una
    /// capa cada vez.</summary>
    bool CloseInnerLayer() => false;
}

internal static class EditorSnapshot
{
    public static string Of(params object?[] values) => JsonSerializer.Serialize(values);
}
