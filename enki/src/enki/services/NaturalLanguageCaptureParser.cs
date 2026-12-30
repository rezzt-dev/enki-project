using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using enki.Models;

namespace enki.Services;

/// <summary>Qué ha reconocido el intérprete en un fragmento del texto.</summary>
public enum CaptureTokenKind
{
    Date,
    Time,
    Priority,
    Tag
}

/// <summary>Qué elementos puede reconocer el intérprete. Las preferencias de Ajustes › General › Captura
/// rápida eligen cuáles se buscan: un tipo desactivado se queda como texto del título.
/// <see cref="Dates"/> agrupa fechas y horas, porque una hora sola ya se resuelve a un día.</summary>
[Flags]
public enum CaptureParseKinds
{
    None = 0,
    Dates = 1,
    Priority = 2,
    Tags = 4,
    All = Dates | Priority | Tags
}

/// <summary>Fragmento reconocido del texto de la captura. <see cref="Key"/> lo identifica para poder
/// ignorarlo desde la vista previa (<c>date</c>, <c>time</c>, <c>priority</c> o <c>tag:nombre</c>).</summary>
public sealed record CaptureToken(CaptureTokenKind Kind, int Start, int Length, string Text, string Key);

/// <summary>Resultado de interpretar la primera línea de una captura: el título limpio y lo entendido.
/// <see cref="Date"/> ya está resuelta: con solo una hora, es hoy si esa hora no ha pasado y mañana si sí.</summary>
public sealed record CaptureParseResult(
    string Title,
    DateOnly? Date,
    TimeOnly? Time,
    KanbanPriority? Priority,
    IReadOnlyList<string> Tags,
    IReadOnlyList<CaptureToken> Tokens)
{
    public bool HasDetails => Date is not null || Priority is not null || Tags.Count > 0;

    /// <summary>Instante local de vencimiento. Sin hora es la medianoche local, que es como Kanban guarda
    /// una fecha sin hora (<see cref="KanbanCard.IsPastDue"/>).</summary>
    public DateTime? DueLocal => Date is { } date ? date.ToDateTime(Time ?? TimeOnly.MinValue, DateTimeKind.Local) : null;

    public static CaptureParseResult Plain(string title) => new(title, null, null, null, [], []);
}

/// <summary>Intérprete local y determinista de fechas, horas, prioridad y etiquetas en lenguaje natural
/// para la captura rápida (FC-03): «llamar al dentista mañana 10h !alta #salud». Entiende español e inglés
/// a la vez —sus palabras clave no chocan— y no usa IA ni red. Lo que no reconoce se queda en el título.
///
/// <para>Las fechas numéricas son el único caso ambiguo entre idiomas (<c>03/04</c>): se leen como mes/día
/// solo si la cultura activa escribe así sus fechas cortas (en-US) y como día/mes en el resto. Por eso la
/// captura enseña siempre lo entendido antes de guardar y deja ignorar cada elemento.</para>
///
/// <para>Los nombres de mes solo cuentan junto a un número de día («15 de marzo», «march 15»), porque
/// «may» y «march» son también palabras corrientes en inglés.</para></summary>
public static class NaturalLanguageCaptureParser
{
    /// <summary>Hora por defecto de un recordatorio con fecha pero sin hora.</summary>
    public static readonly TimeOnly DefaultReminderTime = new(9, 0);

    private const string L = @"(?<![\p{L}\p{N}])";
    private const string R = @"(?![\p{L}\p{N}])";
    private const RegexOptions Options = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

    private static readonly Dictionary<string, int> Months = new(StringComparer.Ordinal)
    {
        ["enero"] = 1, ["ene"] = 1, ["january"] = 1, ["jan"] = 1,
        ["febrero"] = 2, ["feb"] = 2, ["february"] = 2,
        ["marzo"] = 3, ["mar"] = 3, ["march"] = 3,
        ["abril"] = 4, ["abr"] = 4, ["april"] = 4, ["apr"] = 4,
        ["mayo"] = 5, ["may"] = 5,
        ["junio"] = 6, ["jun"] = 6, ["june"] = 6,
        ["julio"] = 7, ["jul"] = 7, ["july"] = 7,
        ["agosto"] = 8, ["ago"] = 8, ["august"] = 8, ["aug"] = 8,
        ["septiembre"] = 9, ["setiembre"] = 9, ["sep"] = 9, ["sept"] = 9, ["september"] = 9,
        ["octubre"] = 10, ["oct"] = 10, ["october"] = 10,
        ["noviembre"] = 11, ["nov"] = 11, ["november"] = 11,
        ["diciembre"] = 12, ["dic"] = 12, ["december"] = 12, ["dec"] = 12
    };

    private static readonly Dictionary<string, DayOfWeek> Weekdays = new(StringComparer.Ordinal)
    {
        ["lunes"] = DayOfWeek.Monday, ["monday"] = DayOfWeek.Monday,
        ["martes"] = DayOfWeek.Tuesday, ["tuesday"] = DayOfWeek.Tuesday,
        ["miercoles"] = DayOfWeek.Wednesday, ["wednesday"] = DayOfWeek.Wednesday,
        ["jueves"] = DayOfWeek.Thursday, ["thursday"] = DayOfWeek.Thursday,
        ["viernes"] = DayOfWeek.Friday, ["friday"] = DayOfWeek.Friday,
        ["sabado"] = DayOfWeek.Saturday, ["saturday"] = DayOfWeek.Saturday,
        ["domingo"] = DayOfWeek.Sunday, ["sunday"] = DayOfWeek.Sunday
    };

    private static readonly Dictionary<string, int> NumberWords = new(StringComparer.Ordinal)
    {
        ["un"] = 1, ["una"] = 1, ["a"] = 1, ["an"] = 1, ["one"] = 1,
        ["dos"] = 2, ["two"] = 2, ["tres"] = 3, ["three"] = 3, ["cuatro"] = 4, ["four"] = 4,
        ["cinco"] = 5, ["five"] = 5
    };

    private static readonly string MonthAlternation = string.Join("|", Months.Keys.OrderByDescending(k => k.Length));
    private static readonly string WeekdayAlternation = string.Join("|", Weekdays.Keys);
    private static readonly string NumberAlternation = @"\d{1,3}|" + string.Join("|", NumberWords.Keys.OrderByDescending(k => k.Length));

    /// <summary>Preposiciones que acompañan a una fecha y desaparecen con ella del título.</summary>
    private const string DatePreposition = @"(?:(?:para\s+(?:el\s+)?|el\s+(?:dia\s+)?|on\s+|by\s+|due\s+|for\s+|antes\s+del?\s+)?)";

    private static readonly Regex TagPattern = new(
        @"(?<![\p{L}\p{N}_#/&])#(?<tag>[\p{L}\p{N}_\-/]*\p{L}[\p{L}\p{N}_\-/]*)", Options, RegexSafety.MatchTimeout);

    private static readonly Regex PriorityPattern = new(
        @"(?<!\S)!(?<p>alta|alto|high|media|medio|medium|normal|baja|bajo|low|1|2|3)" + R, Options, RegexSafety.MatchTimeout);

    private static readonly Regex[] TimePatterns =
    [
        new(L + @"(?:(?:a\s+las?|at|@)\s+)?(?<h>\d{1,2})(?::(?<m>\d{2}))?\s*(?<ampm>am|pm|a\.m\.|p\.m\.)(?![\p{L}])", Options, RegexSafety.MatchTimeout),
        new(L + @"(?:(?:a\s+las?|at|@)\s+)?(?<h>\d{1,2}):(?<m>\d{2})(?:\s*h" + R + ")?" + @"(?:\s+de\s+la\s+(?<period>manana|tarde|noche))?", Options, RegexSafety.MatchTimeout),
        new(L + @"(?:(?:a\s+las?|at|@)\s+)?(?<h>\d{1,2})h(?<m>\d{2})?" + R + @"(?:\s+de\s+la\s+(?<period>manana|tarde|noche))?", Options, RegexSafety.MatchTimeout),
        new(L + @"(?:a\s+las?|at)\s+(?<h>\d{1,2})(?![\d:./])(?:\s+de\s+la\s+(?<period>manana|tarde|noche))?" + R, Options, RegexSafety.MatchTimeout),
        new(L + @"(?:(?:a\s+|at\s+)?(?:mediodia|noon))" + R, Options, RegexSafety.MatchTimeout)
    ];

    private static readonly Regex IsoDatePattern = new(
        L + DatePreposition + @"(?<y>\d{4})-(?<mo>\d{1,2})-(?<d>\d{1,2})" + R, Options, RegexSafety.MatchTimeout);

    private static readonly Regex NumericDatePattern = new(
        L + DatePreposition + @"(?<a>\d{1,2})(?<sep>[/-])(?<b>\d{1,2})(?:\k<sep>(?<y>\d{4}|\d{2}))?" + @"(?![\p{L}\p{N}/-])", Options, RegexSafety.MatchTimeout);

    private static readonly Regex DayMonthPattern = new(
        L + DatePreposition + @"(?<d>\d{1,2})(?:\s+de)?\s+(?<mon>" + MonthAlternation + @")\.?(?:,?\s+(?:de\s+)?(?<y>\d{4}))?" + R, Options, RegexSafety.MatchTimeout);

    private static readonly Regex MonthDayPattern = new(
        L + DatePreposition + @"(?<mon>" + MonthAlternation + @")\.?\s+(?<d>\d{1,2})(?:st|nd|rd|th)?(?:,?\s+(?<y>\d{4}))?" + R, Options, RegexSafety.MatchTimeout);

    private static readonly Regex RelativeWordPattern = new(
        L + DatePreposition + @"(?<w>pasado\s+manana|day\s+after\s+tomorrow|(?<!la\s)manana|tomorrow|hoy|today|tonight|esta\s+noche)" + R, Options, RegexSafety.MatchTimeout);

    private static readonly Regex RelativeOffsetPattern = new(
        L + @"(?:en|dentro\s+de|in)\s+(?<n>" + NumberAlternation + @")\s+(?<u>dias?|semanas?|mes(?:es)?|anos?|days?|weeks?|months?|years?)" + R, Options, RegexSafety.MatchTimeout);

    private static readonly Regex NextWeekPattern = new(
        L + DatePreposition + @"(?:la\s+semana\s+que\s+viene|la\s+proxima\s+semana|proxima\s+semana|next\s+week)" + R, Options, RegexSafety.MatchTimeout);

    private static readonly Regex WeekendPattern = new(
        L + DatePreposition + @"(?:este\s+fin\s+de\s+semana|el\s+fin\s+de\s+semana|fin\s+de\s+semana|this\s+weekend|the\s+weekend|weekend)" + R, Options, RegexSafety.MatchTimeout);

    private static readonly Regex WeekdayPattern = new(
        L + @"(?:(?:para|on|by|for)\s+)?(?:(?<mod>el\s+proximo|el\s+proxima|proximo|proxima|el|este|esta|next|this|on)\s+)?(?<wd>" + WeekdayAlternation + ")" + R, Options, RegexSafety.MatchTimeout);

    /// <summary>Interpreta la primera línea de <paramref name="text"/>. Los elementos cuya clave esté en
    /// <paramref name="ignoredKeys"/> se devuelven en <see cref="CaptureParseResult.Tokens"/> pero no se
    /// aplican ni se quitan del título: así la vista previa puede ofrecer volver a activarlos. Solo se buscan
    /// los tipos de <paramref name="kinds"/>; el resto del texto queda en el título tal cual.</summary>
    public static CaptureParseResult Parse(string? text, DateTime now, CultureInfo culture,
        IReadOnlySet<string>? ignoredKeys = null, CaptureParseKinds kinds = CaptureParseKinds.All)
    {
        var line = FirstLine(text);
        if (line.Trim().Length == 0) return CaptureParseResult.Plain(string.Empty);
        if (kinds == CaptureParseKinds.None) return CaptureParseResult.Plain(line.Trim());

        var folded = Fold(line);
        var today = DateOnly.FromDateTime(now);
        var occupied = new bool[line.Length];
        var tokens = new List<CaptureToken>();
        DateOnly? date = null;
        TimeOnly? time = null;
        KanbanPriority? priority = null;
        var tags = new List<string>();

        bool IsIgnored(string key) => ignoredKeys?.Contains(key) == true;

        // Etiquetas sobre el texto original: conservan mayúsculas y acentos tal cual se escribieron.
        IEnumerable<Match> tagMatches = kinds.HasFlag(CaptureParseKinds.Tags) ? TagPattern.Matches(line) : [];
        foreach (var match in tagMatches)
        {
            var tag = match.Groups["tag"].Value.TrimEnd('-', '/');
            if (tag.Length == 0) continue;
            var key = "tag:" + tag.ToLowerInvariant();
            if (tokens.Any(t => t.Key == key)) continue;
            Claim(match.Index, match.Length);
            tokens.Add(new CaptureToken(CaptureTokenKind.Tag, match.Index, match.Length, match.Value, key));
            if (!IsIgnored(key)) tags.Add(tag);
        }

        if (kinds.HasFlag(CaptureParseKinds.Priority) &&
            FirstFree(PriorityPattern, folded, occupied) is { } priorityMatch && ParsePriority(priorityMatch.Groups["p"].Value) is { } parsedPriority)
        {
            Claim(priorityMatch.Index, priorityMatch.Length);
            tokens.Add(new CaptureToken(CaptureTokenKind.Priority, priorityMatch.Index, priorityMatch.Length,
                line.Substring(priorityMatch.Index, priorityMatch.Length), "priority"));
            if (!IsIgnored("priority")) priority = parsedPriority;
        }

        // La hora antes que la fecha: «10:30» o «a las 10 de la mañana» no deben leerse como fecha numérica
        // ni como «mañana».
        foreach (var pattern in kinds.HasFlag(CaptureParseKinds.Dates) ? TimePatterns : [])
        {
            if (FirstFree(pattern, folded, occupied) is not { } timeMatch || ParseTime(timeMatch) is not { } parsedTime) continue;
            Claim(timeMatch.Index, timeMatch.Length);
            tokens.Add(new CaptureToken(CaptureTokenKind.Time, timeMatch.Index, timeMatch.Length,
                line.Substring(timeMatch.Index, timeMatch.Length).Trim(), "time"));
            if (!IsIgnored("time")) time = parsedTime;
            break;
        }

        var dateMatch = kinds.HasFlag(CaptureParseKinds.Dates) ? FindDate(folded, occupied, today, culture) : null;
        if (dateMatch is { } found)
        {
            Claim(found.Index, found.Length);
            tokens.Add(new CaptureToken(CaptureTokenKind.Date, found.Index, found.Length,
                line.Substring(found.Index, found.Length).Trim(), "date"));
            if (!IsIgnored("date")) date = found.Date;
        }

        // Solo una hora: hoy si todavía no ha pasado, mañana si sí.
        if (date is null && time is { } onlyTime)
            date = TimeOnly.FromDateTime(now) < onlyTime ? today : today.AddDays(1);

        var applied = tokens.Where(t => !IsIgnored(t.Key)).ToList();
        var title = BuildTitle(line, applied);
        if (title.Length == 0) title = line.Trim();

        return new CaptureParseResult(title, date, time, priority, tags, tokens.OrderBy(t => t.Start).ToList());

        void Claim(int start, int length)
        {
            for (var i = start; i < start + length && i < occupied.Length; i++) occupied[i] = true;
        }
    }

    private readonly record struct DateMatch(int Index, int Length, DateOnly Date);

    private static DateMatch? FindDate(string folded, bool[] occupied, DateOnly today, CultureInfo culture)
    {
        var candidates = new List<DateMatch>();

        void Add(Regex pattern, Func<Match, DateOnly?> resolve)
        {
            foreach (Match match in pattern.Matches(folded))
            {
                if (IsOccupied(occupied, match.Index, match.Length)) continue;
                if (resolve(match) is { } resolved) { candidates.Add(new DateMatch(match.Index, match.Length, resolved)); break; }
            }
        }

        Add(IsoDatePattern, m => TryDate(Int(m, "y"), Int(m, "mo"), Int(m, "d")));
        Add(NumericDatePattern, m =>
        {
            // «1-2» sin año suele ser un intervalo, no una fecha: con guion se exige el año.
            if (m.Groups["sep"].Value == "-" && !m.Groups["y"].Success) return null;
            var a = Int(m, "a");
            var b = Int(m, "b");
            var monthFirst = culture.DateTimeFormat.ShortDatePattern.TrimStart().StartsWith('M');
            var (day, month) = monthFirst ? (b, a) : (a, b);
            return m.Groups["y"].Success ? TryDate(FullYear(Int(m, "y")), month, day) : NextAnnual(today, month, day);
        });
        Add(DayMonthPattern, m => ResolveTextual(m, today));
        Add(MonthDayPattern, m => ResolveTextual(m, today));
        Add(RelativeWordPattern, m => Normalize(m.Groups["w"].Value) switch
        {
            "pasado manana" or "day after tomorrow" => today.AddDays(2),
            "manana" or "tomorrow" => today.AddDays(1),
            _ => today
        });
        Add(RelativeOffsetPattern, m =>
        {
            var raw = m.Groups["n"].Value;
            var amount = int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n
                : NumberWords.GetValueOrDefault(raw);
            if (amount <= 0) return null;
            var unit = m.Groups["u"].Value;
            if (unit.StartsWith("semana", StringComparison.Ordinal) || unit.StartsWith("week", StringComparison.Ordinal)) return today.AddDays(amount * 7);
            if (unit.StartsWith("mes", StringComparison.Ordinal) || unit.StartsWith("month", StringComparison.Ordinal)) return today.AddMonths(amount);
            if (unit.StartsWith("ano", StringComparison.Ordinal) || unit.StartsWith("year", StringComparison.Ordinal)) return today.AddYears(amount);
            return today.AddDays(amount);
        });
        Add(NextWeekPattern, _ => NextWeekday(today, DayOfWeek.Monday, allowToday: false));
        Add(WeekendPattern, _ => NextWeekday(today, DayOfWeek.Saturday, allowToday: true));
        Add(WeekdayPattern, m =>
        {
            var day = Weekdays[m.Groups["wd"].Value];
            var modifier = Normalize(m.Groups["mod"].Value);
            return NextWeekday(today, day, allowToday: modifier is "este" or "esta" or "this");
        });

        // La primera fecha del texto gana, sea del tipo que sea.
        return candidates.Count == 0 ? null : candidates.MinBy(c => c.Index);
    }

    private static DateOnly? ResolveTextual(Match match, DateOnly today)
    {
        if (!Months.TryGetValue(match.Groups["mon"].Value.ToLowerInvariant(), out var month)) return null;
        var day = Int(match, "d");
        return match.Groups["y"].Success ? TryDate(Int(match, "y"), month, day) : NextAnnual(today, month, day);
    }

    /// <summary>Fecha sin año: este año si aún no ha pasado, el siguiente si ya pasó.</summary>
    private static DateOnly? NextAnnual(DateOnly today, int month, int day)
    {
        if (TryDate(today.Year, month, day) is { } thisYear && thisYear >= today) return thisYear;
        return TryDate(today.Year + 1, month, day) ?? TryDate(today.Year, month, day);
    }

    private static DateOnly NextWeekday(DateOnly today, DayOfWeek target, bool allowToday)
    {
        var delta = ((int)target - (int)today.DayOfWeek + 7) % 7;
        if (delta == 0 && !allowToday) delta = 7;
        return today.AddDays(delta);
    }

    private static DateOnly? TryDate(int year, int month, int day) =>
        year is >= 1900 and <= 9999 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
            ? new DateOnly(year, month, day)
            : null;

    private static int FullYear(int year) => year < 100 ? 2000 + year : year;

    private static TimeOnly? ParseTime(Match match)
    {
        var text = Normalize(match.Value);
        if (text.Contains("mediodia", StringComparison.Ordinal) || text.Contains("noon", StringComparison.Ordinal))
            return new TimeOnly(12, 0);
        var hour = Int(match, "h");
        var minute = match.Groups["m"].Success ? Int(match, "m") : 0;
        if (minute > 59) return null;
        var ampm = match.Groups["ampm"].Value.Replace(".", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        if (ampm.Length > 0)
        {
            if (hour is < 1 or > 12) return null;
            hour = ampm == "pm" ? hour % 12 + 12 : hour % 12;
        }
        else if (match.Groups["period"].Value is "tarde" or "noche" && hour < 12)
        {
            hour += 12;
        }
        return hour is >= 0 and <= 23 ? new TimeOnly(hour, minute) : null;
    }

    private static KanbanPriority? ParsePriority(string value) => value.ToLowerInvariant() switch
    {
        "alta" or "alto" or "high" or "1" => KanbanPriority.High,
        "media" or "medio" or "medium" or "normal" or "2" => KanbanPriority.Medium,
        "baja" or "bajo" or "low" or "3" => KanbanPriority.Low,
        _ => null
    };

    private static Match? FirstFree(Regex pattern, string text, bool[] occupied)
    {
        foreach (Match match in pattern.Matches(text))
            if (!IsOccupied(occupied, match.Index, match.Length)) return match;
        return null;
    }

    private static bool IsOccupied(bool[] occupied, int start, int length)
    {
        for (var i = start; i < start + length && i < occupied.Length; i++)
            if (occupied[i]) return true;
        return false;
    }

    private static int Int(Match match, string group) =>
        int.Parse(match.Groups[group].Value, NumberStyles.None, CultureInfo.InvariantCulture);

    /// <summary>Quita del título los fragmentos aplicados, junta los espacios y retira los signos de
    /// puntuación que hayan quedado colgando en los extremos.</summary>
    private static string BuildTitle(string line, IReadOnlyList<CaptureToken> applied)
    {
        var builder = new StringBuilder(line.Length);
        var index = 0;
        foreach (var token in applied.OrderBy(t => t.Start))
        {
            if (token.Start < index) continue;
            builder.Append(line, index, token.Start - index).Append(' ');
            index = token.Start + token.Length;
        }
        builder.Append(line, index, line.Length - index);
        var collapsed = Regex.Replace(builder.ToString(), @"\s+", " ", RegexOptions.None, RegexSafety.MatchTimeout);
        collapsed = Regex.Replace(collapsed, @"\s+([,.;:!?])", "$1", RegexOptions.None, RegexSafety.MatchTimeout);
        return collapsed.Trim().Trim(',', ';', ':', '-', '·').Trim();
    }

    private static string FirstLine(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        foreach (var line in normalized.Split('\n'))
            if (line.Trim().Length > 0) return line;
        return string.Empty;
    }

    private static string Normalize(string value) =>
        Regex.Replace(Fold(value).Trim(), @"\s+", " ", RegexOptions.None, RegexSafety.MatchTimeout);

    /// <summary>Minúsculas y sin tildes, carácter a carácter, para que el texto plegado conserve la misma
    /// longitud y cada coincidencia apunte a la misma posición del original.</summary>
    internal static string Fold(string value)
    {
        var chars = new char[value.Length];
        for (var i = 0; i < value.Length; i++)
        {
            var c = char.ToLowerInvariant(value[i]);
            chars[i] = c switch
            {
                'á' or 'à' or 'â' or 'ä' or 'ã' => 'a',
                'é' or 'è' or 'ê' or 'ë' => 'e',
                'í' or 'ì' or 'î' or 'ï' => 'i',
                'ó' or 'ò' or 'ô' or 'ö' or 'õ' => 'o',
                'ú' or 'ù' or 'û' or 'ü' => 'u',
                'ñ' => 'n',
                'ç' => 'c',
                _ => c
            };
        }
        return new string(chars);
    }
}
