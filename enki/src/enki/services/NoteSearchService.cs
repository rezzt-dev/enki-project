using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using enki.Models;

namespace enki.Services;

/// <summary>Búsqueda de texto completo sobre el vault: título, etiquetas y —lo que faltaba— el
/// <b>contenido real</b> de cada nota, con el fragmento de texto donde aparece la coincidencia y su
/// posición exacta en el documento.
///
/// <para>Antes de este servicio, las cuatro superficies de búsqueda de la app (búsqueda global, quick
/// switcher, rejilla de Notas y vista simplificada) comparaban contra <see cref="NoteFile.Preview"/>: los
/// primeros 160 caracteres del cuerpo, aplanados y sin sintaxis Markdown. Todo lo escrito más allá de esos
/// 160 caracteres era imposible de encontrar desde la aplicación, lo que en una app cuyo núcleo es un
/// vault Markdown personal deja el resto del producto sin sentido.</para>
///
/// <para>No mantiene índice propio ni guarda texto derivado: toma las notas del catálogo de
/// <see cref="VaultService"/> y lee cada archivo en el momento, varios a la vez y sin retener ninguno, así
/// que la memoria no crece con el vault (las cifras, en <c>.docs/project-info/busqueda-texto-completo.md</c>).
/// Ese mismo recorrido es el que incluye las notas que viven dentro de sesiones y el que excluye por completo
/// las de una sesión bloqueada, sin filtrado extra aquí.</para></summary>
public sealed class NoteSearchService
{
    /// <summary>Ancho objetivo del fragmento de contexto, en caracteres. Suficiente para reconocer la frase
    /// en el popup de resultados sin que el subtítulo tape el título de la nota.</summary>
    private const int SnippetWidth = 120;

    private readonly VaultService _vaultService;

    public NoteSearchService(VaultService vaultService)
    {
        _vaultService = vaultService;
    }

    /// <summary>Todas las notas del vault (raíz + sesiones desbloqueadas) que casan con
    /// <paramref name="query"/>, como mucho una entrada por nota: la mejor coincidencia de esa nota. El
    /// orden es por relevancia (título exacto, título que empieza por la consulta, título que la contiene,
    /// etiqueta, contenido) y, a igualdad, alfabético por título, para que el resultado no baile entre
    /// pulsaciones.</summary>
    public List<NoteSearchHit> Search(string query, int maxResults = 200, CancellationToken token = default) =>
        SearchIn(() => _vaultService.SnapshotAllNotesAcrossVault(token), query, maxResults, token);

    /// <summary>Igual que <see cref="Search"/> pero acotado a las notas directamente dentro de
    /// <paramref name="folderPath"/>, sin bajar a sus subcarpetas — el alcance del buscador de la rejilla de
    /// Notas, que filtra lo que el usuario está viendo en ese momento.</summary>
    public List<NoteSearchHit> SearchFolder(string folderPath, string query, int maxResults = 200, CancellationToken token = default) =>
        SearchIn(() => _vaultService.SnapshotNotes(folderPath, SearchOption.TopDirectoryOnly, token), query, maxResults, token);

    /// <summary>Igual que <see cref="Search"/> pero acotado al árbol completo bajo <paramref name="root"/> —
    /// el alcance del buscador de la vista simplificada, que busca en toda la sesión (o en todo el vault)
    /// que el usuario tenga seleccionada.</summary>
    public List<NoteSearchHit> SearchTree(string root, string query, int maxResults = 200, CancellationToken token = default) =>
        SearchIn(() => _vaultService.SnapshotAllNotes(root, token), query, maxResults, token);

    private List<NoteSearchHit> SearchIn(Func<List<NoteFile>> snapshot, string query, int maxResults,
        CancellationToken token)
    {
        query = query?.Trim() ?? string.Empty;
        return query.Length == 0 ? [] : Search(snapshot(), query, maxResults, token);
    }

    /// <summary><see cref="Search"/> sobre una lista de notas que ya tiene quien llama.</summary>
    internal List<NoteSearchHit> Search(IReadOnlyList<NoteFile> notes, string query, int maxResults,
        CancellationToken token)
    {
        var hits = new NoteSearchHit?[notes.Count];
        VaultService.RunInParallel(Enumerable.Range(0, notes.Count), index =>
        {
            var note = notes[index];
            hits[index] = _vaultService.ScanContent(note, content => BestHitFor(note, content, query));
        }, token);
        return Ranked(hits, maxResults);
    }

    /// <summary>Lo que se sabe sin abrir ningún archivo: los aciertos de título y de etiqueta, en el orden en
    /// el que salen en <see cref="Search"/>, que los pone por delante de los de contenido. No cuenta
    /// apariciones en el cuerpo.</summary>
    internal static List<NoteSearchHit> SearchTitlesAndTags(IReadOnlyList<NoteFile> notes, string query,
        int maxResults) =>
        Ranked(notes.Select(note => BestHitFor(note, default, query)), maxResults);

    /// <summary>Ordena y copia las notas que salen de aquí. A igualdad de peso y título se respeta el orden
    /// del catálogo, para que el resultado no cambie entre pulsaciones.</summary>
    private static List<NoteSearchHit> Ranked(IEnumerable<NoteSearchHit?> hits, int maxResults) =>
        hits
            .OfType<NoteSearchHit>()
            .OrderBy(RelevanceRank)
            .ThenBy(h => h.Note.Title, StringComparer.OrdinalIgnoreCase)
            .Take(maxResults)
            .Select(h => h.WithNote(h.Note.Clone()))
            .ToList();

    /// <summary>La coincidencia de mayor peso dentro de una sola nota, o null si no hay ninguna. El cuerpo
    /// se examina siempre, incluso cuando el título ya casó, porque <see cref="NoteSearchHit.MatchCount"/>
    /// cuenta las apariciones reales en el texto.</summary>
    private static NoteSearchHit? BestHitFor(NoteFile note, ReadOnlySpan<char> content, string query)
    {
        var contentOffset = content.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        var matchCount = contentOffset < 0 ? 0 : CountOccurrences(content[contentOffset..], query);

        if (note.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return new NoteSearchHit
            {
                Note = note,
                Field = NoteSearchField.Title,
                MatchCount = matchCount
            };
        }

        if (note.Tags.Any(tag => tag.Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            return new NoteSearchHit
            {
                Note = note,
                Field = NoteSearchField.Tag,
                MatchCount = matchCount
            };
        }

        if (contentOffset < 0) return null;

        return new NoteSearchHit
        {
            Note = note,
            Field = NoteSearchField.Content,
            Offset = contentOffset,
            // Solo cuenta \n: el editor trabaja sobre el texto crudo, así que \r\n es un salto en los dos.
            LineNumber = content[..contentOffset].Count('\n') + 1,
            MatchCount = matchCount,
            Snippet = BuildSnippet(content, contentOffset, query.Length)
        };
    }

    /// <summary>Peso de ordenación: cuanto menor, más arriba. Un título que <em>es</em> la consulta va
    /// antes que uno que empieza por ella, y ambos antes que cualquier acierto en el cuerpo.</summary>
    private static int RelevanceRank(NoteSearchHit hit) => hit.Field switch
    {
        NoteSearchField.Title => 0,
        NoteSearchField.Tag => 1,
        _ => 2
    };

    private static int CountOccurrences(ReadOnlySpan<char> haystack, string needle)
    {
        var count = 0;
        int found;
        while ((found = haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            count++;
            haystack = haystack[(found + needle.Length)..];
        }
        return count;
    }

    /// <summary>Recorta la línea que contiene el acierto a <see cref="SnippetWidth"/> caracteres alrededor
    /// de él, con elipsis en los extremos que se hayan cortado. Se queda dentro de la línea a propósito: un
    /// fragmento que cruza saltos de línea se lee como una frase que la nota no contiene.</summary>
    private static string BuildSnippet(ReadOnlySpan<char> content, int offset, int queryLength)
    {
        var lineStart = content[..Math.Min(offset + 1, content.Length)].LastIndexOf('\n') + 1;
        var lineEnd = content[offset..].IndexOf('\n');
        lineEnd = lineEnd < 0 ? content.Length : offset + lineEnd;

        var line = content[lineStart..Math.Max(lineStart, lineEnd)].Trim('\r');
        var offsetInLine = offset - lineStart;

        if (line.Length <= SnippetWidth) return line.Trim().ToString();

        // Centra la ventana en el acierto, pero sin salirse por ninguno de los dos extremos de la línea.
        var start = Math.Max(0, offsetInLine - (SnippetWidth - queryLength) / 2);
        start = Math.Min(start, Math.Max(0, line.Length - SnippetWidth));
        var length = Math.Min(SnippetWidth, line.Length - start);

        var snippet = line.Slice(start, length).Trim().ToString();
        if (start > 0) snippet = "…" + snippet;
        if (start + length < line.Length) snippet += "…";
        return snippet;
    }
}
