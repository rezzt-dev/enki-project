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
