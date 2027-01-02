using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>Una nota enorme no puede impedir leer el resto del vault: el extracto y los wikilinks usan
/// expresiones regulares con tiempo límite, y su excepción abortaba el recorrido completo.</summary>
public sealed class VaultServiceLargeNoteTests : IDisposable
{
    private const int FiveMegabytes = 5 * 1024 * 1024;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-large-note-" + Guid.NewGuid().ToString("N"));

    public VaultServiceLargeNoteTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static string Repeat(string text, int length)
    {
        var builder = new StringBuilder(length + text.Length);
        while (builder.Length < length) builder.Append(text);
        return builder.ToString();
    }

    private VaultService VaultWith(string largeContent)
    {
        var vaultPath = Path.Combine(_root, "vault");
        Directory.CreateDirectory(vaultPath);
        File.WriteAllText(Path.Combine(vaultPath, "grande.md"), largeContent);
        File.WriteAllText(Path.Combine(vaultPath, "normal.md"), "# Normal\n\nTexto **corto** con [[grande]].");
        var vault = new VaultService(new SettingsService(_root));
        vault.SetVaultPath(vaultPath);
        return vault;
    }

    [Theory]
    [InlineData("Texto con **negrita**, [enlace](https://example.com) y [[nota]] normal.\n")]
    [InlineData("palabra suelta , en una sola línea ")]
    [InlineData("[")]
    [InlineData("![")]
    [InlineData("[[sin cerrar ")]
    [InlineData("[a](")]
    [InlineData("--- ")]
    [InlineData("> ")]
    public void AFiveMegabyteNote_DoesNotBreakReadingTheVault(string unit)
    {
        var vault = VaultWith("# Grande\n\n" + Repeat(unit, FiveMegabytes));

        var notes = vault.GetAllNotesAcrossVaultWithContent();

        Assert.Equal(["Grande", "Normal"], notes.Select(n => n.Note.Title).Order());
        Assert.Equal("Texto corto con grande.", notes.Single(n => n.Note.Title == "Normal").Note.Preview);
        Assert.True(notes.Single(n => n.Note.Title == "Grande").Note.Preview.Length <= 161);
        Assert.Equal(2, vault.GetNotes().Count);
    }

    [Theory]
    [InlineData("Texto con [[nota]] normal.\n")]
    [InlineData("[")]
    [InlineData("[[sin cerrar ")]
    [InlineData("[[a|b ")]
    [InlineData("[[a] ")]
    public void AFiveMegabyteNote_DoesNotBreakExtractingWikiLinks(string unit)
    {
        var targets = WikiLinkParser.ExtractTargets("[[primera]]\n" + Repeat(unit, FiveMegabytes));

        Assert.Equal("primera", targets[0]);
    }

    [Fact]
    public void AnEmbeddedImage_StaysOutOfThePreview()
    {
        var vault = VaultWith("# Grande\n\nAntes ![foto](data:image/png;base64," + Repeat("QUJD", FiveMegabytes) + ") después.");

        Assert.Equal("Antes foto después.", vault.GetNotes().Single(n => n.Title == "Grande").Preview);
    }

    [Fact]
    public void ATitleAfterALongBody_IsStillFound()
    {
        var vault = VaultWith(Repeat("Una línea de texto.\n", FiveMegabytes) + "# Título final\n");

        Assert.Contains(vault.GetNotes(), n => n.Title == "Título final");
    }

    /// <summary>El recorrido lineal debe reconocer exactamente lo mismo que la expresión regular a la que
    /// sustituye, también en textos mal formados.</summary>
    [Fact]
    public void WikiLinkOccurrences_MatchTheOriginalPattern()
    {
        var pattern = new Regex(@"\[\[([^\]|#]+?)(?:[|#][^\]]*)?\]\]");
        const string alphabet = "[[[]]]|#a \n";
        var random = new Random(20270101);

        for (var i = 0; i < 100_000; i++)
        {
            var text = new string(Enumerable.Range(0, random.Next(1, 24)).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray());
            var expected = pattern.Matches(text)
                .Where(m => m.Groups[1].Value.Trim().Length > 0)
                .Select(m => (m.Groups[1].Value.Trim(), m.Index, m.Index + m.Length, m.Value));

            Assert.Equal(expected, WikiLinkParser.FindOccurrences(text).Select(o => (o.Target, o.Start, o.End, o.RawText)));
        }
    }
}
