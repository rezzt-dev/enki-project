using System.Collections.Generic;
using System.Threading.Tasks;
using enki.Models;

namespace enki.Services;

/// <summary>Las notas que ve un buscador mientras está abierto. Recorrer un vault grande cuesta más de lo que
/// puede tardar en responder una tecla, así que se recorre al primer uso y se reutiliza hasta que el buscador
/// se cierra, el vault cambia o se descarta contenido (al bloquear una sesión). Son las instancias del
/// catálogo, de solo lectura. Se usa desde el hilo de interfaz.</summary>
public sealed class OpenSearchNotes
{
    private readonly VaultService _vaultService;
    private Task<List<NoteFile>>? _notes;
    private long _epoch;

    public OpenSearchNotes(VaultService vaultService)
    {
        _vaultService = vaultService;
        vaultService.ContentChanged += Forget;
    }

    public Task<List<NoteFile>> GetAsync()
    {
        var epoch = _vaultService.ContentPurgeEpoch;
        var notes = _notes;
        if (notes is null or { IsFaulted: true } || _epoch != epoch)
        {
            _epoch = epoch;
            // Sin token: quien deje de esperar no anula el recorrido que reutilizará la siguiente tecla.
            _notes = notes = Task.Run(() => _vaultService.SnapshotAllNotesAcrossVault());
        }
        return notes;
    }

    /// <summary>La siguiente búsqueda vuelve a recorrer el vault.</summary>
    public void Forget() => _notes = null;
}
