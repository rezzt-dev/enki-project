using System;
using System.IO;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Snippets del editor (FC-04): la vista detecta <c>;nombre</c> al pulsar espacio o tabulador y
/// pregunta aquí por su expansión. El texto sale de <c>&lt;vault&gt;/.enki/snippets/</c> a través de
/// <see cref="SnippetService"/>, con las mismas variables que las plantillas y el título de esta nota.</summary>
public sealed partial class EditorViewModel
{
    private SnippetService? _snippets;

    /// <summary>Reloj de la expansión; los tests lo fijan para no depender de la hora real.</summary>
    internal Func<DateTime> SnippetClock { get; set; } = () => DateTime.Now;

    /// <summary>Expansión de la abreviatura que acaba en <paramref name="caret"/>, o null si no hay ninguna,
    /// si no existe ese snippet, si los snippets están desactivados o si el cursor está en código o en el
    /// frontmatter.</summary>
    public SnippetExpansion? TryExpandSnippet(string text, int caret)
    {
        if (!EditorPreferences.SnippetsEnabled) return null;
        if (SnippetExpander.FindTrigger(text, caret) is not { } trigger) return null;
        _snippets ??= new SnippetService(_vaultService);
        string? content;
        try { content = _snippets.TryGet(trigger.Name); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Warning("No se pudo leer un snippet", ex);
            return null;
        }
        if (content is null || SnippetExpander.IsInCodeOrFrontMatter(text, trigger.Start)) return null;
        return SnippetExpander.Expand(trigger.Start, caret - trigger.Start, content, Title, SnippetClock());
    }

    /// <summary>Expansión de un snippet elegido desde el menú <c>/</c>, que sustituye a
    /// <c>/texto</c> (de <paramref name="start"/> a <paramref name="start"/> + <paramref name="length"/>).</summary>
    public SnippetExpansion? ExpandSnippetByName(string name, int start, int length)
    {
        _snippets ??= new SnippetService(_vaultService);
        try
        {
            return _snippets.TryGet(name) is { } content
                ? SnippetExpander.Expand(start, length, content, Title, SnippetClock())
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Warning("No se pudo leer un snippet", ex);
            return null;
        }
    }

    /// <summary>Snippets del vault para el menú <c>/</c>; vacío si no se pueden leer.</summary>
    private System.Collections.Generic.List<Snippet> ListSnippets()
    {
        _snippets ??= new SnippetService(_vaultService);
        try { return _snippets.List(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Warning("No se pudo leer la carpeta de snippets", ex);
            return [];
        }
    }
}
