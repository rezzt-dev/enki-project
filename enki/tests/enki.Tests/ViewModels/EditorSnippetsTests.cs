using System;
using System.IO;
using System.Linq;
using enki.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.ViewModels;

/// <summary>FC-04 en el editor: la expansión usa el título de la nota abierta, respeta el ajuste global y
/// los snippets aparecen en el menú <c>/</c> al filtrar.</summary>
[Collection("LocalizationMutatingTests")]
public sealed class EditorSnippetsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-editor-snippets-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        EditorPreferences.SnippetsEnabled = true;
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private (EditorViewModel Editor, SnippetService Snippets) Create()
    {
        var settings = new SettingsService(Path.Combine(_root, "config"));
        var vault = new VaultService(settings);
        vault.InitializeVault(Path.Combine(_root, "vault"), seedWelcomeNote: false);
        var note = vault.CreateNote("Diario de obra", vault.VaultPath, "# Diario de obra\n");
        var editor = new EditorViewModel(vault, note, onBack: () => { }, onChanged: () => { })
        {
            SnippetClock = () => new DateTime(2026, 12, 1, 9, 30, 0)
        };
        return (editor, new SnippetService(vault));
    }

    [Fact]
    public void TryExpandSnippet_UsesNoteTitleAndVariables()
    {
        var (editor, snippets) = Create();
        snippets.Save(null, "cab", "{{title}} · {{date}}");
        const string text = "Inicio ;cab";

        var expansion = editor.TryExpandSnippet(text, text.Length);

        Assert.NotNull(expansion);
        Assert.Equal("Diario de obra · 2026-12-01", expansion.Value.Text);
        Assert.Equal(7, expansion.Value.Start);
        Assert.Equal(4, expansion.Value.Length);
    }

    [Fact]
    public void TryExpandSnippet_RespectsSettingCodeAndUnknownNames()
    {
        var (editor, snippets) = Create();
        snippets.Save(null, "cab", "x");

        Assert.Null(editor.TryExpandSnippet("```\n;cab", 8));
        Assert.Null(editor.TryExpandSnippet(";otro", 5));
        EditorPreferences.SnippetsEnabled = false;
        Assert.Null(editor.TryExpandSnippet(";cab", 4));
    }

    [Fact]
    public void SlashMenu_ListsSnippetsOnlyWhenFiltering()
    {
        var (editor, snippets) = Create();
        snippets.Save(null, "firma", "Ana");

        editor.SlashCommands.IsOpen = true;
        Assert.DoesNotContain(editor.SlashCommands.FilteredCommands, c => c.Command.SnippetName is not null);

        editor.SlashCommands.Filter = "fir";
        var item = Assert.Single(editor.SlashCommands.FilteredCommands, c => c.Command.SnippetName == "firma");
        Assert.Contains(";firma", item.Command.Label);
        Assert.Equal("Ana", editor.ExpandSnippetByName("firma", 0, 4)!.Value.Text);
    }
}
