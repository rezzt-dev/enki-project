using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>El catálogo de metadatos, el índice de enlaces y la búsqueda en flujo: que listar sin releer no
/// deje nada atrasado ni a la vista lo que ya no debe estarlo.</summary>
public sealed class VaultCatalogTests : IDisposable
{
    private readonly string _storage = Path.Combine(Path.GetTempPath(), "enki-catalog-" + Guid.NewGuid().ToString("N"));
    private readonly string _vaultDir;
    private readonly VaultService _vault;

    public VaultCatalogTests()
    {
        _vaultDir = Path.Combine(_storage, "vault");
        _vault = new VaultService(new SettingsService(_storage));
        _vault.InitializeVault(_vaultDir, seedWelcomeNote: false);
    }

    public void Dispose()
    {
        if (Directory.Exists(_storage)) Directory.Delete(_storage, recursive: true);
    }

    private string Write(string name, string content, Encoding? encoding = null)
    {
        var path = Path.Combine(_vaultDir, name + ".md");
        File.WriteAllText(path, content, encoding ?? new UTF8Encoding(false));
        return path;
    }

    private string[] Titles() => _vault.GetAllNotesAcrossVault().Select(n => n.Title).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public void Listing_ReflectsChangesMadeOutsideTheApp()
    {
        var path = Write("uno", "# Antes");
        Assert.Equal(["Antes"], Titles());

        File.WriteAllText(path, "# Después, y más largo");
        Write("dos", "# Nueva");
        Assert.Equal(["Después, y más largo", "Nueva"], Titles());

        File.Delete(path);
        Assert.Equal(["Nueva"], Titles());
    }

    [Fact]
    public void Listing_DoesNotReadAgainWhatHasNotChanged()
    {
        var path = Write("uno", "# AAAA");
        var stamp = DateTime.UtcNow.AddDays(-1);
        File.SetLastWriteTimeUtc(path, stamp);
        Titles();

        // Misma fecha y mismo tamaño: si el listado abriera el archivo vería el título nuevo.
        File.WriteAllText(path, "# BBBB");
        File.SetLastWriteTimeUtc(path, stamp);

        Assert.Equal(["AAAA"], Titles());
    }

    [Fact]
    public void ListedNotes_AreCopies()
    {
        Write("uno", "# Original");
        var listed = Assert.Single(_vault.GetAllNotesAcrossVault());

        listed.Title = "Cambiado por quien la pidió";

        Assert.Equal(["Original"], Titles());
    }

    [Fact]
    public void RenameNote_RewritesTheLinkingNotesAndAnnouncesOnce()
    {
        Write("Destino", "# Destino");
        var linking = Write("Origen", "Va a [[Destino]] y a [[Otra]].");
        var untouched = Write("Aparte", "# Aparte");
        var stamp = File.GetLastWriteTimeUtc(untouched);
        var target = _vault.GetAllNotesAcrossVault().Single(n => n.FileNameWithoutExtension == "Destino");
        var announced = 0;
        _vault.ContentChanged += () => announced++;

        _vault.RenameNote(target, "Renombrada");

        Assert.Equal("Va a [[Renombrada]] y a [[Otra]].", File.ReadAllText(linking));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(untouched));
        Assert.Equal(1, announced);
    }

    [Fact]
    public void ReplaceTagAcrossVault_AnnouncesOnce()
    {
        for (var i = 0; i < 5; i++) Write("nota" + i, $"---\ntags: [vieja]\n---\n\n# Nota {i}");
        var announced = 0;
        _vault.ContentChanged += () => announced++;

        var changed = _vault.ReplaceTagAcrossVault(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "vieja" }, "nueva");

        Assert.Equal(5, changed);
        Assert.Equal(1, announced);
        Assert.All(_vault.GetAllNotesAcrossVault(), n => Assert.Equal(["nueva"], n.Tags));
    }

    [Fact]
    public void Batch_AnnouncesOnceWhenTheOutermostCloses()
    {
        var announced = 0;
        _vault.ContentChanged += () => announced++;

        using (_vault.BeginBatch())
        {
            _vault.CreateNote("primera");
            using (_vault.BeginBatch()) _vault.CreateNote("segunda");
            Assert.Equal(0, announced);
        }

        Assert.Equal(1, announced);
        using (_vault.BeginBatch()) { }
        Assert.Equal(1, announced);
    }

    [Fact]
    public void LinkingTo_UsesTheSameResolutionAsWikiLinks()
    {
        Write("Nombre", "# Otro título");
        Write("Segunda", "# Nombre");
        Write("Enlaza", "[[Nombre]] [[Nombre]] [[Repetido]]");
        Write("Tres", "# Repetido");
        Write("Cuatro", "# Repetido");
        var notes = _vault.GetAllNotesAcrossVault();
        var index = new NoteLinkIndex(notes);
        NoteFile Named(string name) => notes.Single(n => n.FileNameWithoutExtension == name);

        // El nombre de archivo gana al título, y un enlace ambiguo no apunta a ninguna.
        Assert.Equal("Enlaza", Assert.Single(index.LinkingTo(Named("Nombre").FullPath)).FileNameWithoutExtension);
        Assert.Empty(index.LinkingTo(Named("Segunda").FullPath));
        Assert.Empty(index.LinkingTo(Named("Tres").FullPath));
        Assert.Empty(index.LinkingTo(Named("Cuatro").FullPath));
    }

    [Fact]
    public void LockingASession_RemovesItsNotesFromListingAndSearch()
    {
        var sessions = new SessionService(_vault);
        var (session, _) = sessions.CreateEncrypted("Privada", "contraseña-larga-1");
        _vault.CreateNote("secreta", session.RootPath, "# Secreta\n\npalabra reservada");
        var search = new NoteSearchService(_vault);
        Assert.Single(_vault.GetAllNotesAcrossVault());
        Assert.Single(search.Search("reservada"));

        sessions.Lock(session);

        Assert.Empty(_vault.GetAllNotesAcrossVault());
        Assert.Empty(search.Search("reservada"));
        Assert.Empty(search.Search("Secreta"));
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-8-bom")]
    [InlineData("utf-16le")]
    [InlineData("utf-16be")]
    [InlineData("latin1")]
    public void Search_FindsTextInEveryEncoding(string name)
    {
        Encoding encoding = name switch
        {
            "utf-8" => new UTF8Encoding(false),
            "utf-8-bom" => new UTF8Encoding(true),
            "utf-16le" => Encoding.Unicode,
            "utf-16be" => Encoding.BigEndianUnicode,
            _ => Encoding.Latin1
        };
        Write("nota", "# Cabecera\r\n\r\nEl diseño del año.\r\nFin.", encoding);

        var hit = Assert.Single(new NoteSearchService(_vault).Search("diseño"));

        Assert.Equal(NoteSearchField.Content, hit.Field);
        Assert.Equal("El diseño del año.", hit.Snippet);
        Assert.Equal(3, hit.LineNumber);
        Assert.Equal(_vault.ReadContent(hit.Note).IndexOf("diseño", StringComparison.Ordinal), hit.Offset);
    }

    [Fact]
    public void Search_FindsTextInANoteTooLargeForThePooledBuffers()
    {
        Write("enorme", new string('x', 2_000_000) + "\nla aguja");

        var hit = Assert.Single(new NoteSearchService(_vault).Search("aguja"));

        Assert.Equal(2, hit.LineNumber);
        Assert.Equal("la aguja", hit.Snippet);
    }

    [Fact]
    public void Search_TitlesAndTagsComeFirstAndMatchTheFullSearch()
    {
        Write("a", "# Plan de viaje\n\nplan plan");
        Write("b", "---\ntags: [plan]\n---\n\n# Otra");
        Write("c", "# Sin más\n\nun plan cualquiera");
        var search = new NoteSearchService(_vault);

        var known = NoteSearchService.SearchTitlesAndTags(_vault.GetAllNotesAcrossVault(), "plan", 200);
        var all = search.Search("plan");

        Assert.Equal(3, all.Count);
        Assert.Equal(known.Select(h => h.Note.FullPath), all.Take(known.Count).Select(h => h.Note.FullPath));
        Assert.Equal(all.Count - 1, known.Count);
    }

    [Fact]
    public async Task OpenSearchNotes_ReusesTheListUntilTheVaultChanges()
    {
        var path = Write("uno", "# Uno");
        var open = new OpenSearchNotes(_vault);
        var first = open.GetAsync();
        Assert.Same(first, open.GetAsync());
        Assert.Single(await first);

        _vault.CreateNote("dos");
        Assert.Equal(2, (await open.GetAsync()).Count);

        File.Delete(path);
        open.Forget();
        Assert.Single(await open.GetAsync());
    }
}
