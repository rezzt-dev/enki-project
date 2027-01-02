using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Lo que cambia en Documentos cuando una pestaña guarda su nota. Un guardado no crea, mueve ni borra
/// nada: basta con la tarjeta, la fila del árbol y las etiquetas de esa nota. La recarga completa queda para los
/// cambios estructurales.</summary>
public sealed partial class NotesViewModel
{
    /// <summary>La carpeta que enseña la rejilla, sin filtrar, tal como la dejó la última recarga: es de donde
    /// salen los chips de etiquetas.</summary>
    private readonly Dictionary<string, NoteFile> _listedNotes = new(StringComparer.FromComparison(VaultService.PathComparison));

    private void RememberListedNotes(IReadOnlyList<NoteFile> notes)
    {
        _listedNotes.Clear();
        foreach (var note in notes) _listedNotes[note.FullPath] = note;
    }

    private void OnNoteSaved(NoteFile saved)
    {
        using var span = InteractionTrace.Measure("Notas.ActualizarNota");
        // De la caché, que la escritura acaba de dejar al día.
        if (_vaultService.GetNote(saved.FullPath) is not { } note)
        {
            Reload();
            return;
        }

        UpdateTreeAndSearchRows(note);
        if (IsSelectedSessionLocked || !IsListedFolder(note.FullPath)) return;

        // Con búsqueda, o mirando también las subcarpetas, si la nota sigue casando y dónde queda solo lo
        // dice la consulta, que ya se hace en segundo plano.
        if (NeedsBackgroundListing)
        {
            RefreshListingInBackground();
            return;
        }

        var tagsChanged = !_listedNotes.TryGetValue(note.FullPath, out var previous)
            || !previous.Tags.SequenceEqual(note.Tags, StringComparer.OrdinalIgnoreCase);
        _listedNotes[note.FullPath] = note;

        var selectedTags = TagFilter.SelectedTags.ToList();
        var matches = NoteQueryService.Filter([note], CurrentQuery()).Any()
            && (selectedTags.Count == 0 || note.Tags.Any(tag => selectedTags.Contains(tag, StringComparer.OrdinalIgnoreCase)));
        PlaceCard(note, matches);

        if (tagsChanged)
            TagFilter.Reload(_listedNotes.Values.SelectMany(n => n.Tags).Distinct(StringComparer.OrdinalIgnoreCase));
        IsEmpty = BrowserItems.Count == 0;
        NotifyFilterState();
    }

    private bool IsListedFolder(string notePath)
    {
        var parent = Path.GetDirectoryName(notePath);
        if (parent is null) return false;
        return QueryIncludeSubfolders
            ? VaultService.IsWithinFolder(parent, CurrentFolderPath)
            : VaultService.PathsEqual(parent, CurrentFolderPath);
    }

    /// <summary>Deja la tarjeta de <paramref name="note"/> donde le toca por fecha, que es el orden de la
    /// rejilla, o la retira si ya no casa con los filtros.</summary>
    private void PlaceCard(NoteFile note, bool matches)
    {
        var index = -1;
        for (var i = 0; i < Notes.Count && index < 0; i++)
            if (VaultService.PathsEqual(Notes[i].Note.FullPath, note.FullPath)) index = i;

        // Delante de las tarjetas de notas van las de carpeta.
        var folders = BrowserItems.Count - Notes.Count;
        if (!matches)
        {
            if (index < 0) return;
            Notes.RemoveAt(index);
            BrowserItems.RemoveAt(folders + index);
            return;
        }

        var target = 0;
        for (var i = 0; i < Notes.Count; i++)
            if (i != index && Notes[i].Note.ModifiedUtc > note.ModifiedUtc) target++;

        if (index < 0)
        {
            var card = new NoteCardViewModel(note) { IsPinned = _pinnedItems?.IsNotePinned(note.FullPath) == true };
            Notes.Insert(target, card);
            BrowserItems.Insert(folders + target, card);
            UpdateCutAppearance();
            return;
        }

        Notes[index].UpdateNote(note);
        if (target == index) return;
        Notes.Move(index, target);
        BrowserItems.Move(folders + index, folders + target);
    }

    private void UpdateTreeAndSearchRows(NoteFile note)
    {
        foreach (var row in Flatten(SimpleTreeRoots))
            if (row.IsNote && VaultService.PathsEqual(row.FullPath, note.FullPath)) row.UpdateNote(note);
        foreach (var card in SimpleSearchResults)
            if (VaultService.PathsEqual(card.Note.FullPath, note.FullPath)) card.UpdateNote(note);
    }
}
