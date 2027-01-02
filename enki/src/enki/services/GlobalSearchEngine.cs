using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using enki.Localization;
using enki.Models;
using enki.ViewModels;

namespace enki.Services;

/// <summary>Un acierto de la búsqueda global, sin estado de interfaz: lo justo para pintar la fila y navegar
/// a la entidad real (<see cref="Payload"/>).</summary>
public sealed record GlobalSearchHit(GlobalSearchResultType Type, string Id, string Title, string Subtitle,
    string IconKind, object Payload, int? CaretOffset = null);

/// <summary>Motor de la búsqueda global: notas, tarjetas Kanban, tareas Polar (con la cuenta vinculada) y
/// recordatorios, con los filtros de tipo, estado y vencimiento de <see cref="SavedSearch"/>. Lo comparten
/// el popup de la barra de título (<see cref="GlobalSearchViewModel"/>) y los recuentos en vivo de las
/// búsquedas guardadas (FC-08), así que «lo que cuenta» y «lo que se ve al abrirla» no pueden discrepar.
/// Sin estado ni índice propio: recorre las entidades ya cargadas y delega las notas en
/// <see cref="NoteSearchService"/>. Seguro de llamar desde un hilo de fondo, como ya hacía el popup.</summary>
public sealed class GlobalSearchEngine(
    VaultService vaultService,
    NoteSearchService noteSearchService,
    KanbanService kanbanService,
    PolarTaskService polarTaskService,
    ReminderService reminderService,
    PolarAuthService polarAuthService)
{
    /// <summary>Tope de notas por búsqueda, el mismo que tenía el popup.</summary>
    public const int MaxNoteResults = 200;

    /// <summary>Tope de notas al contar: un recuento real hasta aquí, y «N+» a partir de ahí.</summary>
    public const int MaxCountedResults = 999;

    /// <summary>Tipos que admite la búsqueda, dados los módulos activos (<paramref name="isSourceEnabled"/>).</summary>
    public static bool Includes(SavedSearch criteria, GlobalSearchResultType type, Func<GlobalSearchResultType, bool>? isSourceEnabled)
    {
        if (isSourceEnabled is not null && !isSourceEnabled(type)) return false;
        return type switch
        {
            GlobalSearchResultType.Note => criteria.IncludeNotes && !criteria.UsesTaskFilters,
            GlobalSearchResultType.KanbanCard => criteria.IncludeCards,
            GlobalSearchResultType.PolarTask => criteria.IncludeTasks,
            GlobalSearchResultType.Reminder => criteria.IncludeReminders,
            _ => false
        };
    }

    /// <summary>Todos los aciertos, en el orden del popup (alfabético por título).</summary>
    public List<GlobalSearchHit> Search(SavedSearch criteria, Func<GlobalSearchResultType, bool>? isSourceEnabled = null,
        CancellationToken token = default)
    {
        if (!criteria.HasCriteria) return [];
        var hits = new List<GlobalSearchHit>();
        foreach (var type in Enum.GetValues<GlobalSearchResultType>())
            if (Includes(criteria, type, isSourceEnabled)) hits.AddRange(SearchType(criteria, type, token));
        return hits.OrderBy(h => h.Title, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Número de aciertos, para los recuentos en vivo. Se detiene al pasar de
    /// <see cref="MaxCountedResults"/>: quien lo pinta enseña «999+» y no recorre el resto.</summary>
    public int Count(SavedSearch criteria, Func<GlobalSearchResultType, bool>? isSourceEnabled = null, CancellationToken token = default)
    {
        if (!criteria.HasCriteria) return 0;
        var total = 0;
        foreach (var type in Enum.GetValues<GlobalSearchResultType>())
        {
            if (!Includes(criteria, type, isSourceEnabled)) continue;
            var hits = type == GlobalSearchResultType.Note
                ? SearchNotes(criteria.Text.Trim(), MaxCountedResults + 1, null, token)
                : SearchType(criteria, type, token);
            total += hits.Take(MaxCountedResults + 1 - total).Count();
            if (total > MaxCountedResults) break;
        }
        return total;
    }

    /// <summary>Aciertos de un solo tipo, sin comprobar si el tipo está incluido. Perezoso: el popup lo
    /// materializa dentro de su propio <c>Task.Run</c>.</summary>
    /// <param name="notes">Las notas sobre las que buscar, si quien llama ya las tiene recorridas.</param>
    public IEnumerable<GlobalSearchHit> SearchType(SavedSearch criteria, GlobalSearchResultType type,
        CancellationToken token, IReadOnlyList<NoteFile>? notes = null) => type switch
    {
        GlobalSearchResultType.Note => SearchNotes(criteria.Text.Trim(), MaxNoteResults, notes, token),
        GlobalSearchResultType.KanbanCard => SearchKanban(criteria, token),
        GlobalSearchResultType.PolarTask => SearchPolar(criteria, token),
        GlobalSearchResultType.Reminder => SearchReminders(criteria, token),
        _ => []
    };

    /// <summary>Notas por texto completo (<see cref="NoteSearchService"/>), incluidas las de sesiones
    /// desbloqueadas. Sin texto no hay notas: ningún filtro de nota se puede expresar sin él.</summary>
    private IEnumerable<GlobalSearchHit> SearchNotes(string query, int maxResults,
        IReadOnlyList<NoteFile>? notes, CancellationToken token)
    {
        if (query.Length == 0) yield break;
        var hits = notes is null
            ? noteSearchService.Search(query, maxResults, token)
            : noteSearchService.Search(notes, query, maxResults, token);
        foreach (var hit in hits)
        {
            token.ThrowIfCancellationRequested();
            yield return new GlobalSearchHit(GlobalSearchResultType.Note, hit.Note.FullPath, hit.Note.Title,
                NoteSubtitle(hit), "NoteTextOutline", hit.Note,
                hit.Field == NoteSearchField.Content ? hit.Offset : null);
        }
    }

    /// <summary>El fragmento del cuerpo donde apareció la consulta cuando el acierto fue de contenido y la
    /// ruta relativa de la nota en cualquier otro caso.</summary>
    private string NoteSubtitle(NoteSearchHit hit)
    {
        if (hit.Field == NoteSearchField.Content && !string.IsNullOrWhiteSpace(hit.Snippet)) return hit.Snippet;
        return string.IsNullOrWhiteSpace(vaultService.VaultPath)
            ? hit.Note.FileName
            : Path.GetRelativePath(vaultService.VaultPath, hit.Note.FullPath);
    }

    private IEnumerable<GlobalSearchHit> SearchKanban(SavedSearch criteria, CancellationToken token)
    {
        var query = criteria.Text.Trim();
        foreach (var column in kanbanService.AllColumns)
        foreach (var card in column.Cards)
        {
            token.ThrowIfCancellationRequested();
            if (!MatchesText(query, card.Title, card.Description, card.Tags)) continue;
            var completed = card.IsCompleted || column.Role == CoreColumnRole.Done;
            if (!MatchesStatus(criteria.Status, completed) || !MatchesDue(criteria.Due, card.DueDateUtc, completed)) continue;
            yield return new GlobalSearchHit(GlobalSearchResultType.KanbanCard, card.Id, card.Title,
                kanbanService.ColumnLabel(column), "ViewColumnOutline", card);
        }
    }

    private IEnumerable<GlobalSearchHit> SearchPolar(SavedSearch criteria, CancellationToken token)
    {
        if (!polarAuthService.IsLinked) yield break;
        var query = criteria.Text.Trim();
        foreach (var task in polarTaskService.Store.Tasks.Where(t => !t.IsDeleted))
        {
            token.ThrowIfCancellationRequested();
            if (!MatchesText(query, task.Title, task.Description, task.Tags)) continue;
            if (!MatchesStatus(criteria.Status, task.Completed) || !MatchesDue(criteria.Due, task.DueDateUtc, task.Completed)) continue;
            var list = polarTaskService.Store.Lists.FirstOrDefault(l => l.Id == task.ListId);
            yield return new GlobalSearchHit(GlobalSearchResultType.PolarTask, task.Id, task.Title,
                list?.Title ?? LocalizationService.Instance["Search_UnknownPolarList"], "ListStatus", task);
        }
    }

    private IEnumerable<GlobalSearchHit> SearchReminders(SavedSearch criteria, CancellationToken token)
    {
        var query = criteria.Text.Trim();
        foreach (var reminder in reminderService.ActiveReminders)
        {
            token.ThrowIfCancellationRequested();
            if (!MatchesText(query, reminder.Title, reminder.Description, [])) continue;
            if (!MatchesStatus(criteria.Status, reminder.IsCompleted)
                || !MatchesDue(criteria.Due, reminder.NotifyAtUtc, reminder.IsCompleted)) continue;

            var localNotifyAt = reminder.NotifyAtUtc.ToLocalTime();
            var culture = LocalizationService.Instance.CurrentCulture;
            var subtitle = localNotifyAt.TimeOfDay == TimeSpan.Zero
                ? localNotifyAt.ToString("dd MMM", culture)
                : localNotifyAt.ToString("dd MMM HH:mm", culture);
            yield return new GlobalSearchHit(GlobalSearchResultType.Reminder, reminder.Id, reminder.Title, subtitle,
                "BellRingOutline", reminder);
        }
    }

    /// <summary>Sin texto todo casa (la búsqueda la acotan los filtros); con texto, título, descripción o
    /// alguna etiqueta lo contienen.</summary>
    internal static bool MatchesText(string query, string? title, string? description, IEnumerable<string> tags) =>
        query.Length == 0 || Contains(title, query) || Contains(description, query) || tags.Any(tag => Contains(tag, query));

    internal static bool MatchesStatus(SavedSearchStatus status, bool completed) => status switch
    {
        SavedSearchStatus.Open => !completed,
        SavedSearchStatus.Completed => completed,
        _ => true
    };

    /// <summary>Vencidas: con fecha pasada y sin terminar (mismo corte que el tablero, <see cref="KanbanCard.IsPastDue"/>).
    /// Hoy y próximos 7 días se miden en días locales; los siete días incluyen hoy.</summary>
    internal static bool MatchesDue(SavedSearchDue due, DateTime? dueUtc, bool completed, DateTime? today = null)
    {
        if (due == SavedSearchDue.Any) return true;
        if (due == SavedSearchDue.NoDate) return dueUtc is null;
        if (dueUtc is not { } value) return false;
        var day = value.ToLocalTime().Date;
        var now = today ?? DateTime.Today;
        return due switch
        {
            SavedSearchDue.Overdue => !completed && KanbanCard.IsPastDue(value),
            SavedSearchDue.Today => day == now,
            SavedSearchDue.Next7Days => day >= now && day < now.AddDays(7),
            _ => true
        };
    }

    private static bool Contains(string? text, string query) =>
        text is not null && text.Contains(query, StringComparison.OrdinalIgnoreCase);
}
