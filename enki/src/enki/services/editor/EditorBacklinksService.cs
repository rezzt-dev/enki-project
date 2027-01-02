using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using enki.Localization;
using enki.Models;

namespace enki.Services;

/// <summary>Encuentra qué notas del vault enlazan a una nota objetivo mediante wikilinks.</summary>
public static class EditorBacklinksService
{
    /// <summary>Busca en <paramref name="allNotesWithContent"/> referencias a <paramref name="targetNote"/>,
    /// resolviendo cada wikilink con el mismo criterio que <see cref="WikiLinkParser.ResolveTarget"/>
    /// (nombre de fichero primero, título como respaldo si es inequívoco) en vez del texto plano por título
    /// que se usaba antes — así este panel y el Ctrl+click del editor nunca discrepan sobre a qué nota
    /// apunta un enlace (docs/analisis-proyecto/roadmap.md, Fase 5). Devuelve contexto reducido: la línea
    /// que contiene el primer wikilink de cada nota que resuelve a <paramref name="targetNote"/>.
    ///
    /// <para>Qué notas enlazan sale de <see cref="NoteLinkIndex.LinkingTo"/>; solo esas se leen, con
    /// <paramref name="readContent"/>, para recortar el contexto.</para></summary>
    public static IReadOnlyList<EditorBacklink> FindBacklinks(NoteLinkIndex index, NoteFile targetNote,
        Func<NoteFile, string?> readContent, CancellationToken token = default)
    {
        var result = new List<EditorBacklink>();

        foreach (var note in index.LinkingTo(targetNote.FullPath))
        {
            token.ThrowIfCancellationRequested();
            if (VaultService.PathsEqual(note.FullPath, targetNote.FullPath)) continue;
            if (readContent(note) is not { } content) continue;

            var context = FindFirstLinkContext(content, index, targetNote);
            if (context is null) continue;

            result.Add(new EditorBacklink
            {
                FullPath = note.FullPath,
                Title = note.Title,
                Context = context
            });
        }

        return result;
    }

    /// <summary>Lo mismo sobre notas cuyo contenido ya se tiene.</summary>
    public static IReadOnlyList<EditorBacklink> FindBacklinks(
        IReadOnlyList<(NoteFile Note, string Content)> allNotesWithContent, NoteFile targetNote)
    {
        var (index, read) = NoteLinkIndex.FromContents(allNotesWithContent);
        return FindBacklinks(index, targetNote, read);
    }

    /// <summary>Pushes a warning notification naming how many other notes will be left with a broken
    /// wikilink when <paramref name="note"/> is deleted, never blocking the delete (análisis §3, "Integridad de
    /// la red de enlaces"). No-op when there's nothing to warn about, or when the caller has no
    /// <see cref="NotificationService"/> (tests, headless composition).
    ///
    /// <para>El recorrido del vault va fuera del hilo de interfaz. La nota borrada se añade a lo leído si ya no
    /// está en disco: sin ella, sus propios enlaces entrantes no resolverían a nada.</para></summary>
    public static async Task WarnIfDeletingLeavesBrokenLinksAsync(VaultService vaultService,
        NotificationService? notificationService, NoteFile note)
    {
        if (notificationService is null) return;

        var deleted = note.Clone();
        int count;
        try
        {
            count = await Task.Run(() =>
            {
                // Basta el catálogo: no hace falta leer ninguna nota para contarlas.
                var notes = vaultService.SnapshotAllNotesAcrossVault();
                if (!notes.Exists(note => VaultService.PathsEqual(note.FullPath, deleted.FullPath)))
                    notes.Add(deleted);
                return new NoteLinkIndex(notes).LinkingTo(deleted.FullPath)
                    .Count(note => !VaultService.PathsEqual(note.FullPath, deleted.FullPath));
            });
        }
        catch (Exception ex)
        {
            LogService.Warning($"No se pudieron contar los enlaces a '{deleted.FullPath}'", ex);
            return;
        }
        if (count == 0) return;

        notificationService.PushLocalized(
            LocalizedTextFormatter.Format("Notification_NoteDeletedWithBacklinks_Title"),
            LocalizedTextFormatter.Format("Notification_NoteDeletedWithBacklinks_Message", deleted.Title, LocalizedTextFormatter.PluralFormat("Notification_NoteDeletedWithBacklinks_Notes", count, count)),
            NotificationSeverity.Warning);
    }

    private static string? FindFirstLinkContext(string content, NoteLinkIndex index, NoteFile targetNote)
    {
        foreach (var link in WikiLinkParser.FindOccurrences(content))
        {
            var resolved = index.Resolve(link.Target);
            if (resolved is null || !VaultService.PathsEqual(resolved.FullPath, targetNote.FullPath)) continue;

            return ExtractContext(content, link);
        }

        return null;
    }

    private static string ExtractContext(string content, WikiLinkOccurrence link)
    {
        var lineStart = content.LastIndexOf('\n', link.Start);
        lineStart = lineStart == -1 ? 0 : lineStart + 1;

        var lineEnd = content.IndexOf('\n', link.End);
        if (lineEnd == -1) lineEnd = content.Length;

        var context = content[lineStart..lineEnd].Trim();
        return context.Length > 120 ? context[..120] + "…" : context;
    }
}
