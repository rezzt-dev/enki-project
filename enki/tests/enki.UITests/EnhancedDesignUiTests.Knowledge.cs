using System;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using enki.Controls;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Archivos, Habilidades y Etiquetas en la interfaz mejorada (fase 6a): la cabecera de una fila cabe a
/// 980 × 620, ninguna acción de la predeterminada se pierde al moverse a un menú y las rejillas no recortan
/// filas.</summary>
public sealed partial class EnhancedDesignUiTests
{
    private static void SeedKnowledge(string vault)
    {
        File.WriteAllText(Path.Combine(vault, "datos.csv"), "a;b\n1;2\n");
        File.WriteAllText(Path.Combine(vault, "programa.cs"), "var año = 2026;\n");
        var skills = Path.Combine(vault, ".enki", "skills");
        Directory.CreateDirectory(Path.Combine(skills, "Escritura"));
        Directory.CreateDirectory(Path.Combine(skills, "Vacía"));
        foreach (var name in new[] { "Resumen semanal", "Actas de reunión" })
            File.WriteAllText(Path.Combine(skills, $"{name}.md"),
                $"---\nname: {name}\ndescription: Resume lo hecho.\ntags: [actas]\n---\n# {name}\n");
    }

    private void Show(AppPage page)
    {
        _vm.NavigateCommand.Execute(page);
        Spin(400);
        _window.UpdateLayout();
    }

    [Theory]
    [InlineData("es-ES")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void Knowledge_AtTheMinimumWindow_EveryHeaderIsOneRow(string language)
    {
        Open(980, 620, language, seed: SeedKnowledge);
        foreach (var page in new[] { AppPage.Files, AppPage.Skills, AppPage.TagManager })
        {
            Show(page);
            var bar = Assert.Single(Shown<Border>(), border => border.Classes.Contains("section-header"));
            Assert.Equal(48, bar.Bounds.Height);

            var actions = bar.GetVisualDescendants().OfType<Control>()
                .Where(control => control is Button or ComboBox or SearchBox && control.IsEffectivelyVisible
                    && control.FindAncestorOfType<TextBox>() is null && control.FindAncestorOfType<ComboBox>() is null)
                .ToList();
            Assert.NotEmpty(actions);
            Assert.All(actions, action =>
            {
                Assert.InRange(InWindow(action).Right, 0, InWindow(bar).Right + 0.5);
                Assert.InRange(InWindow(action).Center.Y, InWindow(bar).Top, InWindow(bar).Bottom);
            });
            // Nada encima de nada.
            var ordered = actions.OrderBy(action => InWindow(action).Left).ToList();
            foreach (var (left, right) in ordered.Zip(ordered.Skip(1)))
                Assert.True(InWindow(left).Right <= InWindow(right).Left + 1.5, $"{page}: {left} pisa {right}");
        }
    }

    [Fact]
    public void Files_KeepsEveryActionOfTheDefaultScreen()
    {
        Open(980, 620, seed: SeedKnowledge);
        Show(AppPage.Files);
        var view = Assert.Single(Shown<EnhancedFilesBrowserView>());
        var files = _vm.Files!;

        var commands = view.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible)
            .Select(b => b.Command).ToList();
        Assert.Contains(files.ImportCommand, commands);
        Assert.Contains(files.CreateFolderDialogCommand, commands);
        Assert.Contains(files.ShowTreeViewCommand, commands);

        // Sesión, tipo y orden: los tres desplegables siguen a la vista.
        var combos = view.GetVisualDescendants().OfType<ComboBox>().Where(c => c.IsEffectivelyVisible).ToList();
        Assert.Contains(combos, combo => ReferenceEquals(combo.ItemsSource, files.SessionOptions));
        Assert.Contains(combos, combo => ReferenceEquals(combo.ItemsSource, files.FilterOptions));
        Assert.Contains(combos, combo => ReferenceEquals(combo.ItemsSource, files.SortOptions));

        files.ShowTreeViewCommand.Execute(null);
        Spin(400);
        Assert.Single(Shown<FilesTreeView>());
        files.ShowBrowserViewCommand.Execute(null);
        Spin(400);
        Assert.Single(Shown<EnhancedFilesBrowserView>());
    }

    [Fact]
    public void Skills_SecondaryActionsAreInTheMenus()
    {
        Open(980, 620, seed: SeedKnowledge);
        Show(AppPage.Skills);
        var skills = _vm.Skills!;
        var header = Assert.Single(Shown<EnhancedSkillsHeader>());

        Assert.Contains(skills.NewSkillCommand,
            header.GetVisualDescendants().OfType<Button>().Select(b => b.Command));
        AssertMenuOffers(header, skills.ImportSkillsCommand, skills.ImportSkillsFolderCommand,
            skills.ExportSkillsCommand, skills.OpenSystemSkillsCommand);

        skills.SelectSkillCommand.Execute(skills.Skills.First(skill => skill.Model.Name == "Resumen semanal"));
        Spin(400);
        var detail = Assert.Single(Shown<EnhancedSkillDetailView>());
        var visible = detail.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToList();
        Assert.Contains(visible, button => button.Command == skills.EditSkillCommand);
        AssertMenuOffers(detail, skills.OpenInstallDialogCommand, skills.DuplicateSkillCommand,
            skills.ConvertToPackageCommand, skills.ExportSkillsCommand, skills.CopySkillContentCommand,
            skills.OpenSkillLocationCommand, skills.RequestDeleteSkillCommand);

        // Guardar es la acción llena del editor.
        skills.EditSkillCommand.Execute(skills.SelectedSkill);
        Spin(400);
        var editor = Assert.Single(Shown<EnhancedSkillEditorView>());
        Assert.Contains("pill-primary", editor.FindControl<Button>("SaveButton")!.Classes);
    }

    private void AssertMenuOffers(Control owner, params ICommand[] commands)
    {
        var button = Assert.Single(owner.GetVisualDescendants().OfType<Button>(),
            b => b.Flyout is MenuFlyout && b.IsEffectivelyVisible);
        button.Flyout!.ShowAt(button);
        Spin(300);
        var offered = ((MenuFlyout)button.Flyout).Items.OfType<MenuItem>().Select(item => item.Command).ToList();
        Assert.All(commands, command => Assert.Contains(command, offered));
        button.Flyout.Hide();
        Spin(100);
    }

    [Theory]
    [InlineData(980, 620)]
    [InlineData(1320, 820)]
    public void Skills_GridKeepsEveryRowInside(int width, int height)
    {
        Open(width, height, seed: SeedKnowledge);
        Show(AppPage.Skills);
        var grid = Assert.Single(Shown<AdaptiveWrapPanel>());

        Assert.Equal(_vm.Skills!.BrowserItems.Count, grid.Children.Count);
        Assert.All(grid.Children, card => Assert.InRange(card.Bounds.Bottom, 1, grid.Bounds.Height + 0.5));
    }

    [Fact]
    public void Tags_MergeWaitsForTwoTags()
    {
        Open(980, 620, seed: vault =>
            File.WriteAllText(Path.Combine(vault, "Etiquetada.md"), "---\ntags: [diseño, año]\n---\nTexto.\n"));
        Show(AppPage.TagManager);
        var tags = _vm.TagManager!;
        var header = Assert.Single(Shown<EnhancedTagsHeader>());
        var merge = header.GetVisualDescendants().OfType<Button>().Single(b => b.Command == tags.RequestMergeCommand);
        Assert.False(merge.IsEffectivelyEnabled);

        foreach (var box in Shown<CheckBox>().Take(2)) box.IsChecked = true;
        Spin(200);
        Assert.True(merge.IsEffectivelyEnabled);
    }
}
