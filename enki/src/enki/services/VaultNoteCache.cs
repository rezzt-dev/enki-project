using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using enki.Models;

namespace enki.Services;

/// <summary>Lo que <see cref="VaultService"/> recuerda de las notas, en dos almacenes con vidas distintas
/// que comparten cerrojo y purga:
///
/// <para><b>Catálogo de metadatos.</b> Una entrada por nota leída (ruta, título, extracto, etiquetas,
/// propiedades, fecha, tamaño y enlaces salientes). No se desaloja: listar, ordenar y resolver enlaces no
/// puede depender de cuánto texto quepa en memoria.</para>
///
/// <para><b>Caché de contenido.</b> El texto de las notas usadas hace poco, con un tope en bytes y desalojo
/// de la menos usada en tiempo constante. Un recorrido de todo el vault no entra en ella: expulsaría lo que
/// el usuario tiene entre manos y, si el vault no cabe, se expulsaría a sí mismo antes de reutilizarse.</para>
///
/// <para>La vigencia de cada entrada se comprueba contra la fecha de modificación y el tamaño del archivo,
/// que la enumeración del directorio ya trae, así que un cambio hecho fuera de Enki se recoge en el
/// siguiente recorrido aunque se haya perdido su aviso. Las escrituras de la aplicación llaman además a
/// <see cref="Put"/> o <see cref="Invalidate"/>.</para>
///
/// <para>Las <see cref="NoteFile"/> del catálogo son de solo lectura: un cambio sustituye la entrada, nunca
/// la modifica. Quien entregue una fuera de <see cref="VaultService"/> debe clonarla.</para></summary>
internal sealed class VaultNoteCache
{
    private const long DefaultContentBudgetBytes = 16L * 1024 * 1024;

    private readonly object _lock = new();
    private readonly Dictionary<string, CatalogEntry> _catalog;
    private readonly Dictionary<string, LinkedListNode<ContentEntry>> _contents;

    /// <summary>Delante, la usada más recientemente.</summary>
    private readonly LinkedList<ContentEntry> _recency = new();

    private readonly long _contentBudgetBytes;
    private long _contentBytes;
    private long _purgeEpoch;

    public VaultNoteCache(long contentBudgetBytes = DefaultContentBudgetBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(contentBudgetBytes);
        _contentBudgetBytes = contentBudgetBytes;
        _catalog = new Dictionary<string, CatalogEntry>(PathComparer());
        _contents = new Dictionary<string, LinkedListNode<ContentEntry>>(PathComparer());
    }

    private static StringComparer PathComparer() =>
        VaultService.PathComparison == StringComparison.OrdinalIgnoreCase
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

    private readonly record struct CatalogEntry(NoteFile Note, DateTime FileWriteUtc, long Length);

    private sealed record ContentEntry(string Path, string Content, DateTime FileWriteUtc, long Length, long Bytes);

    /// <summary>Cambia cada vez que se purgan entradas por privacidad o cambio de vault (<see cref="InvalidatePrefix"/>
    /// y <see cref="Clear"/>). Un recorrido en segundo plano lo compara para no publicar ni volver a cachear lo
    /// que leyó antes de la purga.</summary>
    internal long PurgeEpoch => Interlocked.Read(ref _purgeEpoch);

    /// <summary>Notas en el catálogo.</summary>
    internal int Count { get { lock (_lock) return _catalog.Count; } }

    /// <summary>Lo que ocupa el texto retenido.</summary>
    internal long ContentBytes { get { lock (_lock) return _contentBytes; } }

    /// <summary>Los metadatos vigentes de <paramref name="fullPath"/>, o null si no están o el archivo ha
    /// cambiado. La instancia es la del catálogo: no se modifica.</summary>
    public NoteFile? TryGetMetadata(string fullPath, DateTime fileWriteUtc, long length)
    {
        lock (_lock)
        {
            return _catalog.TryGetValue(fullPath, out var entry) && entry.FileWriteUtc == fileWriteUtc && entry.Length == length
                ? entry.Note
                : null;
        }
    }

    /// <summary>Anota los metadatos leídos, salvo que haya habido una purga desde <paramref name="epoch"/>.</summary>
    public void Store(string fullPath, NoteFile note, DateTime fileWriteUtc, long length, long epoch)
    {
        lock (_lock)
        {
            if (epoch == _purgeEpoch) _catalog[fullPath] = new CatalogEntry(note, fileWriteUtc, length);
        }
    }

    /// <summary>El contenido retenido de <paramref name="fullPath"/> si sigue vigente.</summary>
    public string? TryGetContent(string fullPath, DateTime fileWriteUtc, long length)
    {
        lock (_lock)
        {
            if (!_contents.TryGetValue(fullPath, out var node)) return null;
            if (node.Value.FileWriteUtc != fileWriteUtc || node.Value.Length != length) return null;
            _recency.Remove(node);
            _recency.AddFirst(node);
            return node.Value.Content;
        }
    }

    /// <summary>Metadatos y contenido de <paramref name="info"/>, leyendo con <paramref name="read"/> lo que
    /// falte y reteniendo ambos. La nota devuelta es siempre una copia: quien renombra cambia su
    /// <c>FullPath</c> y eso no puede alcanzar al catálogo.</summary>
    public (NoteFile Note, string Content) GetOrRead(FileInfo info, Func<FileInfo, (NoteFile Note, string Content)> read)
    {
        var path = info.FullName;
        var writeUtc = info.LastWriteTimeUtc;
        var length = info.Length;

        if (TryGetContent(path, writeUtc, length) is { } cached && TryGetMetadata(path, writeUtc, length) is { } known)
            return (known.Clone(), cached);

        var epoch = PurgeEpoch;
        var result = read(info);
        lock (_lock)
        {
            // Una sesión pudo bloquearse mientras se leía: ese texto ya no se puede quedar en memoria.
            if (epoch == _purgeEpoch) PutUnderLock(path, result.Note, result.Content, writeUtc, length);
        }
        return (result.Note.Clone(), result.Content);
    }

    /// <summary>Anota lo que quien llama ya tiene en la mano (una nota recién escrita), para que la siguiente
    /// lectura no toque el disco.</summary>
    public void Put(string fullPath, NoteFile note, string content, DateTime fileWriteUtc, long length)
    {
        lock (_lock) { PutUnderLock(fullPath, note, content, fileWriteUtc, length); }
    }

    /// <summary>Olvida <paramref name="fullPath"/> — allí donde una nota deja de existir en esa ruta.</summary>
    public void Invalidate(string fullPath)
    {
        lock (_lock)
        {
            _catalog.Remove(fullPath);
            RemoveContentUnderLock(fullPath);
        }
    }

    /// <summary>Olvida todo lo que hay bajo <paramref name="rootPath"/> — al bloquear una sesión: ni su texto
    /// ni sus títulos, extractos o etiquetas pueden seguir en memoria.</summary>
    public void InvalidatePrefix(string rootPath)
    {
        lock (_lock)
        {
            Interlocked.Increment(ref _purgeEpoch);
            var prefix = rootPath.EndsWith(Path.DirectorySeparatorChar) ? rootPath : rootPath + Path.DirectorySeparatorChar;
            bool IsUnderRoot(string key) =>
                key.StartsWith(prefix, VaultService.PathComparison) || string.Equals(key, rootPath, VaultService.PathComparison);

            foreach (var key in _catalog.Keys.Where(IsUnderRoot).ToList()) _catalog.Remove(key);
            foreach (var key in _contents.Keys.Where(IsUnderRoot).ToList()) RemoveContentUnderLock(key);
        }
    }

    /// <summary>Quita las entradas de archivos que ya no existen. <paramref name="seen"/> son las rutas que un
    /// recorrido completo acaba de ver; de las demás (la papelera, por ejemplo) se comprueba el disco.</summary>
    public void Prune(IEnumerable<string> seen)
    {
        List<string> unseen;
        lock (_lock)
        {
            var remaining = new HashSet<string>(_catalog.Keys, PathComparer());
            remaining.ExceptWith(seen);
            unseen = remaining.ToList();
        }
        foreach (var path in unseen.Where(path => !File.Exists(path))) Invalidate(path);
    }

    /// <summary>Lo vacía todo — al cambiar de vault: sus notas no están bajo la ruta del nuevo y se quedarían
    /// en memoria mientras dure.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            Interlocked.Increment(ref _purgeEpoch);
            _catalog.Clear();
            _contents.Clear();
            _recency.Clear();
            _contentBytes = 0;
        }
    }

    private void PutUnderLock(string fullPath, NoteFile note, string content, DateTime fileWriteUtc, long length)
    {
        _catalog[fullPath] = new CatalogEntry(note, fileWriteUtc, length);
        RemoveContentUnderLock(fullPath);

        var bytes = (long)content.Length * sizeof(char);
        // Una nota que no cabe no se retiene: guardarla expulsaría todas las demás para nada.
        if (bytes > _contentBudgetBytes) return;

        _contents[fullPath] = _recency.AddFirst(new ContentEntry(fullPath, content, fileWriteUtc, length, bytes));
        _contentBytes += bytes;
        while (_contentBytes > _contentBudgetBytes && _recency.Last is { } oldest)
            RemoveContentUnderLock(oldest.Value.Path);
    }

    private void RemoveContentUnderLock(string fullPath)
    {
        if (!_contents.Remove(fullPath, out var node)) return;
        _recency.Remove(node);
        _contentBytes -= node.Value.Bytes;
    }
}
