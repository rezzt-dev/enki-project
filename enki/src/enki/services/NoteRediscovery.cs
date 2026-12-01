using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using enki.Models;

namespace enki.Services;

/// <summary>Filtros de la nota al azar (FC-02). Se guardan por vault en <see cref="VaultSettings"/>.</summary>
public sealed record RediscoveryFilter(string Tag, int MinAgeDays)
{
    public static RediscoveryFilter None { get; } = new(string.Empty, 0);
}

/// <summary>Una nota de «un día como hoy»: la fecha que coincide y hace cuántos años fue.</summary>
public sealed record OnThisDayMatch(NoteFile Note, DateOnly Date, int YearsAgo, bool IsCreation);

/// <summary>Selección de notas antiguas para «un día como hoy» y «nota al azar» (FC-02). Lógica pura sobre
/// listas de <see cref="NoteFile"/> ya leídas: no toca el disco ni el reloj, así que el llamante decide qué
/// notas entran (las sesiones bloqueadas nunca llegan aquí, porque <see cref="VaultService"/> no puede
/// leerlas) y qué día es hoy.
///
/// <para>La fecha de creación del sistema de archivos no es fiable tras sincronizar o copiar un vault, así
/// que no se usa. La fecha de una nota sale, por este orden, del nombre de la nota diaria, de una propiedad
/// <c>created</c>/<c>date</c> del frontmatter y, como fecha de edición, de la última modificación.</para></summary>
public static class NoteRediscovery
{
    /// <summary>Propiedades del frontmatter que se aceptan como fecha de creación, en orden de preferencia.</summary>
    private static readonly string[] CreationProperties = ["created", "creado", "date", "fecha"];

    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-ddTHH:mm:ssK", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK", "yyyy/MM/dd"
    ];

    /// <summary>Fecha de creación declarada por la propia nota (nombre de nota diaria o propiedad), o null.</summary>
    public static DateOnly? CreationDate(NoteFile note, NoteTemplate? dailyTemplate = null)
    {
        if (DailyNoteNaming.TryParseDate(note.FileNameWithoutExtension, dailyTemplate, out var daily)) return daily;
        foreach (var key in CreationProperties)
        {
            if (!note.Properties.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw)) continue;
            var value = raw.Trim().Trim('"', '\'');
            if (DateTime.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeLocal, out var parsed))
                return DateOnly.FromDateTime(parsed);
        }
        return null;
    }

    /// <summary>Notas creadas o editadas en este mismo día y mes de años anteriores, de la más antigua a la
    /// más reciente. El 29 de febrero se muestra el 28 en los años no bisiestos para que no desaparezca tres
    /// de cada cuatro años.</summary>
    public static List<OnThisDayMatch> OnThisDay(IEnumerable<NoteFile> notes, DateOnly today, int max,
        NoteTemplate? dailyTemplate = null)
    {
        var matches = new List<OnThisDayMatch>();
        foreach (var note in notes)
        {
            if (CreationDate(note, dailyTemplate) is { } created && IsSameDay(created, today))
            {
                matches.Add(new OnThisDayMatch(note, created, today.Year - created.Year, IsCreation: true));
                continue;
            }
            var modified = DateOnly.FromDateTime(note.ModifiedUtc.ToLocalTime());
            if (IsSameDay(modified, today))
                matches.Add(new OnThisDayMatch(note, modified, today.Year - modified.Year, IsCreation: false));
        }
        return matches
            .OrderByDescending(m => m.YearsAgo)
            .ThenBy(m => m.Note.FullPath, StringComparer.Ordinal)
            .Take(Math.Max(0, max))
            .ToList();
    }

    /// <summary>Si <paramref name="date"/> cae en el mismo día y mes que <paramref name="today"/> en un año
    /// anterior.</summary>
    public static bool IsSameDay(DateOnly date, DateOnly today)
    {
        if (date.Year >= today.Year) return false;
        if (date.Month == today.Month && date.Day == today.Day) return true;
        // 29 de febrero en un año no bisiesto: se celebra el 28.
        return date is { Month: 2, Day: 29 } && today is { Month: 2, Day: 28 } && !DateTime.IsLeapYear(today.Year);
    }

    /// <summary>Notas que cumplen el filtro de etiqueta y antigüedad.</summary>
    public static IEnumerable<NoteFile> ApplyFilter(IEnumerable<NoteFile> notes, RediscoveryFilter filter, DateOnly today,
        NoteTemplate? dailyTemplate = null)
    {
        var tag = filter.Tag.Trim().TrimStart('#');
        foreach (var note in notes)
        {
            if (tag.Length > 0 && !note.Tags.Any(t => string.Equals(t.TrimStart('#'), tag, StringComparison.OrdinalIgnoreCase)))
                continue;
            if (filter.MinAgeDays > 0)
            {
                var date = CreationDate(note, dailyTemplate) ?? DateOnly.FromDateTime(note.ModifiedUtc.ToLocalTime());
                if (date > today.AddDays(-filter.MinAgeDays)) continue;
            }
            yield return note;
        }
    }

    /// <summary>Elige una nota de forma determinista para <paramref name="seed"/>: las candidatas se ordenan
    /// por ruta antes de elegir, así que el mismo día (misma semilla) devuelve la misma nota aunque el
    /// recorrido del disco llegue en otro orden. Así el bloque del Dashboard no cambia en cada repintado.</summary>
    public static NoteFile? PickRandom(IEnumerable<NoteFile> notes, int seed)
    {
        var candidates = notes.OrderBy(n => n.FullPath, StringComparer.Ordinal).ToList();
        if (candidates.Count == 0) return null;
        return candidates[new Random(seed).Next(candidates.Count)];
    }

    /// <summary>Semilla diaria: cambia una vez al día y con cada «otra», nunca al repintar.</summary>
    public static int DailySeed(DateOnly today, int shuffle) => unchecked(today.DayNumber * 31 + shuffle);
}
