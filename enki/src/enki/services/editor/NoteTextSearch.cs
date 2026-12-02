using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace enki.Services;

/// <summary>Opciones del panel Buscar/Reemplazar del editor.</summary>
public readonly record struct TextSearchOptions(bool MatchCase = false, bool WholeWord = false, bool UseRegex = false);

/// <summary>Una coincidencia dentro del documento, en desplazamientos de carácter.</summary>
public readonly record struct TextMatch(int Start, int Length)
{
    public int End => Start + Length;
}

public enum TextSearchError
{
    None,
    /// <summary>La expresión regular no es válida; no se busca ni se reemplaza nada.</summary>
    InvalidPattern,
    /// <summary>La expresión superó el tiempo máximo de evaluación; se descarta el resultado entero.</summary>
    Timeout
}

/// <summary>Resultado de una búsqueda. Con error, <see cref="Matches"/> está vacío: un resultado parcial
/// no sirve para reemplazar con garantías.</summary>
public sealed record TextSearchResult(IReadOnlyList<TextMatch> Matches, TextSearchError Error, bool Truncated)
{
    public static readonly TextSearchResult Empty = new([], TextSearchError.None, false);
}

/// <summary>Búsqueda y reemplazo sobre el texto de una nota, sin dependencias de la vista para poder
/// probarse aislada. El texto literal, la palabra completa y las expresiones regulares comparten un único
/// <see cref="Regex"/>: así el contador, la selección, el resaltado y el reemplazo nunca discrepan sobre
/// qué es una coincidencia.
///
/// <para>Las expresiones del usuario se evalúan con <see cref="RegexSafety.MatchTimeout"/> y las
/// coincidencias de longitud cero se ignoran (<c>^</c>, <c>a*</c>): seleccionarlas no muestra nada y
/// reemplazarlas insertaría texto en cada posición del documento.</para></summary>
public static class NoteTextSearch
{
    /// <summary>Tope de coincidencias que se recogen. Un patrón como <c>.</c> en una nota larga generaría
    /// millones de segmentos; por encima de este número se marca <see cref="TextSearchResult.Truncated"/>
    /// y «reemplazar todo» se niega a actuar sobre un resultado incompleto.</summary>
    public const int MaxMatches = 10_000;

    // Letras, dígitos, marcas combinantes y guion bajo: una «palabra» también en español, con tildes y ñ.
    private const string WordChar = @"[\p{L}\p{Mn}\p{Nd}_]";

    /// <summary>Construye la expresión que representa <paramref name="query"/> con
    /// <paramref name="options"/>, o null con el motivo si no es válida.</summary>
    public static Regex? BuildPattern(string query, TextSearchOptions options, out TextSearchError error)
    {
        error = TextSearchError.None;
        if (string.IsNullOrEmpty(query)) return null;

        var pattern = options.UseRegex ? query : Regex.Escape(query);
        if (options.WholeWord) pattern = $"(?<!{WordChar})(?:{pattern})(?!{WordChar})";

        var regexOptions = RegexOptions.CultureInvariant | RegexOptions.Multiline;
        if (!options.MatchCase) regexOptions |= RegexOptions.IgnoreCase;
        try
        {
            return new Regex(pattern, regexOptions, RegexSafety.MatchTimeout);
        }
        catch (ArgumentException)
        {
            error = TextSearchError.InvalidPattern;
            return null;
        }
    }

    /// <summary>Todas las coincidencias de longitud no nula, en orden.</summary>
    public static TextSearchResult FindAll(string text, string query, TextSearchOptions options)
    {
        var regex = BuildPattern(query, options, out var error);
        if (regex is null) return error == TextSearchError.None ? TextSearchResult.Empty : new([], error, false);
        return FindAll(text, regex);
    }

    public static TextSearchResult FindAll(string text, Regex regex)
    {
        var matches = new List<TextMatch>();
        var started = Stopwatch.StartNew();
        try
        {
            for (var match = regex.Match(text); match.Success; match = match.NextMatch())
            {
                if (started.Elapsed > TimeSpan.FromMilliseconds(250))
                    throw new RegexMatchTimeoutException();
                if (match.Length == 0) continue;
                if (matches.Count == MaxMatches) return new(matches, TextSearchError.None, true);
                matches.Add(new TextMatch(match.Index, match.Length));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return new([], TextSearchError.Timeout, false);
        }
        return new(matches, TextSearchError.None, false);
    }

    /// <summary>Índice de la primera coincidencia que empieza en <paramref name="offset"/> o después; si
    /// no hay ninguna, vuelve al principio (búsqueda circular). -1 si la lista está vacía.</summary>
    public static int NextIndex(IReadOnlyList<TextMatch> matches, int offset)
    {
        if (matches.Count == 0) return -1;
        var index = LowerBound(matches, offset);
        return index < matches.Count ? index : 0;
    }

    /// <summary>Índice de la última coincidencia que empieza antes de <paramref name="offset"/>; si no
    /// hay ninguna, la última del documento. -1 si la lista está vacía.</summary>
    public static int PreviousIndex(IReadOnlyList<TextMatch> matches, int offset)
    {
        if (matches.Count == 0) return -1;
        var index = LowerBound(matches, offset) - 1;
        return index >= 0 ? index : matches.Count - 1;
    }

    /// <summary>Si el rango seleccionado es exactamente una coincidencia, el texto que lo sustituye; si
    /// no, null. En modo expresión regular admite referencias como <c>$1</c>; en modo literal la
    /// sustitución se inserta tal cual, aunque contenga <c>$</c>.</summary>
    public static string? ReplacementForSelection(string text, int selectionStart, int selectionLength,
        Regex regex, string replacement, bool useRegex)
    {
        if (selectionLength <= 0 || selectionStart < 0 || selectionStart + selectionLength > text.Length) return null;
        try
        {
            var match = regex.Match(text, selectionStart);
            if (!match.Success || match.Index != selectionStart || match.Length != selectionLength) return null;
            return useRegex ? match.Result(replacement) : replacement;
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    /// <summary>Planifica «reemplazar todo»: la lista de sustituciones en orden ascendente. Devuelve null
    /// si hay error o el resultado está truncado, porque reemplazar una parte desconocida del documento no
    /// es lo que el usuario pidió.</summary>
    public static IReadOnlyList<(TextMatch Match, string Replacement)>? PlanReplaceAll(string text, Regex regex,
        string replacement, bool useRegex, out TextSearchError error)
    {
        error = TextSearchError.None;
        var plan = new List<(TextMatch, string)>();
        var started = Stopwatch.StartNew();
        try
        {
            for (var match = regex.Match(text); match.Success; match = match.NextMatch())
            {
                if (started.Elapsed > TimeSpan.FromMilliseconds(250))
                    throw new RegexMatchTimeoutException();
                if (match.Length == 0) continue;
                if (plan.Count == MaxMatches) return null;
                plan.Add((new TextMatch(match.Index, match.Length), useRegex ? match.Result(replacement) : replacement));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            error = TextSearchError.Timeout;
            return null;
        }
        return plan;
    }

    /// <summary>Aplica un plan de <see cref="PlanReplaceAll"/> a una cadena. La vista aplica el mismo plan
    /// sobre el documento de AvaloniaEdit de atrás hacia delante; esta versión sirve de referencia en las
    /// pruebas.</summary>
    public static string Apply(string text, IReadOnlyList<(TextMatch Match, string Replacement)> plan)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        var cursor = 0;
        foreach (var (match, replacement) in plan)
        {
            builder.Append(text, cursor, match.Start - cursor).Append(replacement);
            cursor = match.End;
        }
        builder.Append(text, cursor, text.Length - cursor);
        return builder.ToString();
    }

    private static int LowerBound(IReadOnlyList<TextMatch> matches, int offset)
    {
        int low = 0, high = matches.Count;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (matches[mid].Start < offset) low = mid + 1;
            else high = mid;
        }
        return low;
    }
}
