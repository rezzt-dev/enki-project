using System;
using System.Threading;

namespace enki.Services;

/// <summary>Operaciones masivas: mientras hay un lote abierto, <see cref="ContentChanged"/> no se emite por
/// cada archivo, sino una sola vez al cerrarlo. Un fallo a mitad también lo emite, porque lo ya escrito está
/// en disco.</summary>
public sealed partial class VaultService
{
    private readonly object _batchLock = new();
    private int _batchDepth;
    private bool _batchChanged;

    /// <summary>Si hay un lote abierto. Quien reacciona a los avisos del vigilante de archivos los deja pasar
    /// mientras tanto: el cierre del lote ya anuncia el cambio.</summary>
    public bool IsBatching => Volatile.Read(ref _batchDepth) > 0;

    /// <summary>Abre un lote; se pueden anidar y solo cuenta el exterior.</summary>
    public IDisposable BeginBatch()
    {
        lock (_batchLock) _batchDepth++;
        return new Batch(this);
    }

    private void RaiseContentChanged()
    {
        lock (_batchLock)
        {
            if (_batchDepth > 0)
            {
                _batchChanged = true;
                return;
            }
        }
        ContentChanged?.Invoke();
    }

    private void EndBatch()
    {
        lock (_batchLock)
        {
            if (--_batchDepth > 0 || !_batchChanged) return;
            _batchChanged = false;
        }
        ContentChanged?.Invoke();
    }

    private sealed class Batch(VaultService vault) : IDisposable
    {
        private VaultService? _vault = vault;

        public void Dispose() => Interlocked.Exchange(ref _vault, null)?.EndBatch();
    }
}
