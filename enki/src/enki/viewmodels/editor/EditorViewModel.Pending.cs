using System;
using System.Buffers;

namespace enki.ViewModels;

/// <summary>El texto pendiente de guardar. Mientras se teclea no se copia el documento en cada pulsación: se lee
/// al guardar.</summary>
public partial class EditorViewModel
{
    private string? _explicitPending;
    private bool _documentPending;

    /// <summary>Lo que falta por escribir: el texto que se entregó, o el del documento si lo último fue una
    /// edición en él.</summary>
    private string? PendingText
    {
        get => _documentPending ? Document.Text : _explicitPending;
        set
        {
            _explicitPending = value;
            _documentPending = false;
        }
    }

    /// <summary>El documento ha cambiado. Equivale a <see cref="OnTextChanged"/> sin copiar el texto.</summary>
    public void OnDocumentChanged()
    {
        if (IsClosed) return;
        _explicitPending = null;
        _documentPending = true;
        OnContentEdited(!DocumentMatches(_lastSavedContent));
    }

    /// <summary>Compara el documento con <paramref name="text"/> por bloques, sin materializarlo. Deshacer hasta
    /// lo guardado vuelve a dejar la pestaña sin cambios.</summary>
    private bool DocumentMatches(string text)
    {
        if (Document.TextLength != text.Length) return false;

        var buffer = ArrayPool<char>.Shared.Rent(4096);
        try
        {
            using var reader = Document.CreateReader();
            var offset = 0;
            int read;
            while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (!buffer.AsSpan(0, read).SequenceEqual(text.AsSpan(offset, read))) return false;
                offset += read;
            }

            return offset == text.Length;
        }
        finally
        {
            // Puede ser el contenido de una sesión protegida.
            ArrayPool<char>.Shared.Return(buffer, clearArray: true);
        }
    }
}
