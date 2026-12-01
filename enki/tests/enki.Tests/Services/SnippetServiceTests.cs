using System;
using System.IO;
using System.Linq;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>FC-04: almacén de snippets en <c>&lt;vault&gt;/.enki/snippets/</c> y la lógica pura de
/// detección y expansión que usa el editor.</summary>
public sealed class SnippetServiceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 1, 9, 30, 0);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-snippets-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private SnippetService Create()
    {
        var settings = new SettingsService(Path.Combine(_root, "config"));
        var vault = new VaultService(settings);
        vault.InitializeVault(Path.Combine(_root, "vault"), seedWelcomeNote: false);
        return new SnippetService(vault);
    }

    [Fact]
    public void Save_WritesMarkdownFileInsideVault_AndListsIt()
    {
        var service = Create();

        service.Save(null, ";firma", "Un saludo,\nAna\n");

        Assert.True(File.Exists(Path.Combine(service.Directory, "firma.md")));
        var snippet = Assert.Single(service.List());
        Assert.Equal("firma", snippet.Name);
        Assert.Equal("Un saludo,\nAna", snippet.Content);
    }

    [Fact]
    public void TryGet_IsCaseInsensitive_AndNullWhenMissing()
    {
        var service = Create();
        service.Save(null, "reu", "Reunión");

        Assert.Equal("Reunión", service.TryGet("REU"));
        Assert.Null(service.TryGet("otro"));
        Assert.Null(service.TryGet("../fuera"));
    }

    [Fact]
    public void Save_RejectsDuplicatesAndInvalidNames()
    {
        var service = Create();
        service.Save(null, "firma", "A");

        Assert.Throws<DuplicateSnippetException>(() => service.Save(null, "Firma", "B"));
        Assert.Throws<ArgumentException>(() => service.Save(null, "con espacio", "B"));
        Assert.Throws<ArgumentException>(() => service.Save(null, "largo", new string('x', SnippetService.MaximumContentLength + 1)));
        Assert.Equal("A", service.TryGet("firma"));
    }

    [Fact]
    public void Save_WithPreviousName_Renames()
    {
        var service = Create();
        service.Save(null, "vieja", "Texto");
        service.Save(null, "otra", "Otra");

        service.Save("vieja", "nueva", "Texto editado");

        Assert.Equal(["nueva", "otra"], service.List().Select(s => s.Name));
        Assert.Equal("Texto editado", service.TryGet("nueva"));
        Assert.Throws<DuplicateSnippetException>(() => service.Save("nueva", "otra", "x"));
    }

    [Fact]
    public void Delete_RemovesFile()
    {
        var service = Create();
        service.Save(null, "temporal", "x");

        service.Delete("temporal");

        Assert.Empty(service.List());
    }

    [Fact]
    public void List_IgnoresFilesWithInvalidNames()
    {
        var service = Create();
        Directory.CreateDirectory(service.Directory);
        File.WriteAllText(Path.Combine(service.Directory, "no válido.md"), "x");
        File.WriteAllText(Path.Combine(service.Directory, "valido.md"), "y");

        Assert.Equal(["valido"], service.List().Select(s => s.Name));
    }

    [Theory]
    [InlineData(";firma", 6, "firma")]
    [InlineData("hola ;firma", 11, "firma")]
    [InlineData("(;reu", 5, "reu")]
    [InlineData("texto\n;fecha-hoy", 16, "fecha-hoy")]
    public void FindTrigger_DetectsAbbreviationBeforeCaret(string text, int caret, string expected)
    {
        var trigger = SnippetExpander.FindTrigger(text, caret);

        Assert.NotNull(trigger);
        Assert.Equal(expected, trigger.Value.Name);
        Assert.Equal(text.LastIndexOf(';'), trigger.Value.Start);
    }

    [Theory]
    [InlineData("a;firma", 7)]
    [InlineData("firma", 5)]
    [InlineData(";", 1)]
    [InlineData("url;firma", 9)]
    public void FindTrigger_IgnoresAbbreviationGluedToText(string text, int caret)
    {
        Assert.Null(SnippetExpander.FindTrigger(text, caret));
    }

    [Theory]
    [InlineData("---\ntitle: x;firma", true)]
    [InlineData("---\ntags: [a]\n---\ntexto ;firma", false)]
    [InlineData("```\ncodigo ;firma", true)]
    [InlineData("```js\nx\n```\nfuera ;firma", false)]
    [InlineData("~~~~\n```\ndentro ;firma", true)]
    [InlineData("frase con `codigo ;firma", true)]
    [InlineData("frase con `codigo` y ;firma", false)]
    [InlineData("texto normal ;firma", false)]
    public void IsInCodeOrFrontMatter(string text, bool expected)
    {
        Assert.Equal(expected, SnippetExpander.IsInCodeOrFrontMatter(text, text.LastIndexOf(';')));
    }

    [Fact]
    public void Expand_RendersTemplateVariablesAndCursor()
    {
        var expansion = SnippetExpander.Expand(4, 6, "Acta de {{title}} ({{date}})\n- {{cursor}}", "Reunión", Now);

        Assert.Equal("Acta de Reunión (2026-12-01)\n- ", expansion.Text);
        Assert.Equal(expansion.Text.Length, expansion.CaretOffset);
        Assert.Equal(4, expansion.Start);
        Assert.Equal(6, expansion.Length);

        var middle = SnippetExpander.Expand(0, 3, "<{{cursor}}>", "t", Now);
        Assert.Equal("<>", middle.Text);
        Assert.Equal(1, middle.CaretOffset);
    }
}
