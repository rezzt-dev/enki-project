using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using enki.Models;

namespace enki.Services;

/// <summary>Conjunto de notas indexado para resolver wikilinks en tiempo constante, con el mismo criterio que
/// <see cref="WikiLinkParser.ResolveTargetWithStatus"/>: nombre de archivo primero, título como respaldo, y
/// ambiguo cuando coincide más de una. Se construye una vez por recorrido del vault: resolver cada enlace
/// barriendo la lista es cuadrático, y con 20 000 notas costaba varios milisegundos por enlace.</summary>
public sealed class NoteLinkIndex
{
    public static NoteLinkIndex Empty { get; } = new([]);

    // El primer elemento con cada clave y, aparte, las claves repetidas: así no hay una lista por nota.
    private readonly Dictionary<string, NoteFile> _byFileName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, NoteFile> _byTitle = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _repeatedFileNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _repeatedTitles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lazy<Dictionary<string, NoteFile>> _byPath;
    private readonly Lazy<Dictionary<string, List<NoteFile>>> _incoming;

    public NoteLinkIndex(IEnumerable<NoteFile> notes)
    {
        Notes = notes as IReadOnlyList<NoteFile> ?? notes.ToList();
        foreach (var note in Notes)
        {
            Add(_byFileName, _repeatedFileNames, Path.GetFileNameWithoutExtension(note.FullPath), note);
            Add(_byTitle, _repeatedTitles, note.Title, note);
        }
        _byPath = new(() =>
        {
            var map = new Dictionary<string, NoteFile>(Notes.Count, StringComparer.Ordinal);
            foreach (var note in Notes) map[Path.GetFullPath(note.FullPath)] = note;
            return map;
        });
        _incoming = new(BuildIncoming);
    }

    public IReadOnlyList<NoteFile> Notes { get; }

    /// <summary>La nota de una ruta ya normalizada con <see cref="Path.GetFullPath(string)"/>.</summary>
    public NoteFile? FindByFullPath(string normalizedPath) => _byPath.Value.GetValueOrDefault(normalizedPath);

    public (WikiLinkResolution Status, NoteFile? Note) ResolveWithStatus(string target)
    {
        if (_byFileName.TryGetValue(target, out var byName))
            return _repeatedFileNames.Contains(target)
                ? (WikiLinkResolution.Ambiguous, null)
                : (WikiLinkResolution.Resolved, byName);

        if (_byTitle.TryGetValue(target, out var byTitle))
            return _repeatedTitles.Contains(target)
                ? (WikiLinkResolution.Ambiguous, null)
                : (WikiLinkResolution.Resolved, byTitle);

        return (WikiLinkResolution.Broken, null);
    }

    public NoteFile? Resolve(string target) => ResolveWithStatus(target).Note;

    /// <summary>Notas del conjunto con algún enlace saliente (<see cref="NoteFile.OutgoingLinks"/>) que
    /// resuelve a <paramref name="fullPath"/>, en el orden del conjunto y contando la propia si se enlaza.
    /// El índice inverso se construye en la primera consulta.</summary>
    public IReadOnlyList<NoteFile> LinkingTo(string fullPath) =>
        _incoming.Value.TryGetValue(fullPath, out var sources) ? sources : [];

    private Dictionary<string, List<NoteFile>> BuildIncoming()
    {
        var map = new Dictionary<string, List<NoteFile>>(StringComparer.FromComparison(VaultService.PathComparison));
        foreach (var note in Notes)
        foreach (var link in note.OutgoingLinks)
        {
            if (Resolve(link) is not { } target) continue;
            if (!map.TryGetValue(target.FullPath, out var sources)) map[target.FullPath] = sources = [];
            // Varios enlaces de la misma nota al mismo destino cuentan una vez.
            if (sources.Count == 0 || !ReferenceEquals(sources[^1], note)) sources.Add(note);
        }
        return map;
    }

    /// <summary>El índice de unas notas cuyo contenido ya se tiene, y cómo leerlo. Anota los enlaces en
    /// copias de las notas, así que vale para listas montadas a mano.</summary>
    public static (NoteLinkIndex Index, Func<NoteFile, string?> Read) FromContents(
        IEnumerable<(NoteFile Note, string Content)> notes)
    {
        var contents = new Dictionary<string, string>(StringComparer.FromComparison(VaultService.PathComparison));
        var copies = new List<NoteFile>();
        foreach (var (note, content) in notes)
        {
            var copy = note.Clone();
            copy.OutgoingLinks = WikiLinkParser.ExtractTargets(content);
            contents[copy.FullPath] = content;
            copies.Add(copy);
        }
        return (new NoteLinkIndex(copies), note => contents.GetValueOrDefault(note.FullPath));
    }

    /// <summary>El nombre que, escrito dentro de <c>[[…]]</c>, resuelve a <paramref name="note"/> y a
    /// ninguna otra: el nombre de archivo si es único, el título en su defecto.</summary>
    public string? LinkNameFor(NoteFile note)
    {
        var fileName = Path.GetFileNameWithoutExtension(note.FullPath);
        if (Resolve(fileName) is { } byName && VaultService.PathsEqual(byName.FullPath, note.FullPath)) return fileName;
        if (!string.IsNullOrWhiteSpace(note.Title)
            && Resolve(note.Title) is { } byTitle && VaultService.PathsEqual(byTitle.FullPath, note.FullPath)) return note.Title;
        return null;
    }

    private static void Add(Dictionary<string, NoteFile> map, HashSet<string> repeated, string key, NoteFile note)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        if (!map.TryAdd(key, note)) repeated.Add(key);
    }
}
