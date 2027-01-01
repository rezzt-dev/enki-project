using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using enki.Services;
using enki.ViewModels;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Lo que solo se ve al repasar la mejorada entera: textos que se salen de su hueco, filas que el
/// teclado no alcanzaba y la rejilla de Inicio que se siembra al personalizar.</summary>
public sealed partial class EnhancedDesignUiTests
{
    /// <summary>Los textos visibles que no caben en su hueco y no lo dicen con puntos suspensivos.</summary>
    private void CollectClippedText(string where, System.Collections.Generic.List<string> found)
    {
        Spin(200);
        _window.UpdateLayout();
        foreach (var text in Shown<TextBlock>())
        {
            if (string.IsNullOrWhiteSpace(text.Text) || text.Bounds.Width < 1) continue;
            var layout = text.TextLayout;
            var width = text.Bounds.Width - text.Padding.Left - text.Padding.Right;
            var height = text.Bounds.Height - text.Padding.Top - text.Padding.Bottom;
            var shifted = text.TextAlignment is TextAlignment.Center or TextAlignment.Right
                          && !double.IsInfinity(layout.MaxWidth) && layout.MaxWidth > width + 2;
            var wide = layout.Width > width + 2 && !layout.TextLines.Any(line => line.HasCollapsed);
            if (shifted || wide || layout.Height > height + 2) found.Add($"{where}: {text.Text}");
        }
    }

    [Theory]
    [InlineData("es-ES", 980, 620)]
    [InlineData("de-DE", 980, 620)]
    [InlineData("fr-FR", 980, 620)]
    [InlineData("es-ES", 1320, 820)]
    public void EverySectionAndSettingsPage_ShowsItsTextWhole(string language, int width, int height)
    {
        Open(width, height, language);
        var found = new System.Collections.Generic.List<string>();
        foreach (var page in Enum.GetValues<AppPage>().Where(page => page != AppPage.Settings))
        {
            _vm.NavigateCommand.Execute(page);
            CollectClippedText(page.ToString(), found);
        }
        _vm.OpenSettingsCommand.Execute(null);
        Spin(300);
        foreach (var section in Enum.GetValues<SettingsSection>())
        {
            _vm.Settings!.SelectSectionCommand.Execute(section);
            CollectClippedText($"Ajustes/{section}", found);
        }
        Assert.Empty(found);
    }

    [Fact]
    public void SkillFolderRow_IsReachedWithTab_AndEnterOpensIt()
    {
        Open(1320, 820, seed: vault => Directory.CreateDirectory(Path.Combine(vault, ".enki", "skills", "Escritura")));
        _vm.NavigateCommand.Execute(AppPage.Skills);
        Spin(500);
        _window.UpdateLayout();
        var row = Shown<Border>().First(border => border.Classes.Contains("folder-row")
                                                  && border.DataContext is SkillFolderViewModel);

        Shown<TextBox>().First().Focus(NavigationMethod.Tab);
        for (var step = 0; step < 120 && !ReferenceEquals(Focused, row); step++) Press(Key.Tab);
        Assert.Same(row, Focused);

        Press(Key.Enter);
        Assert.Same(row.DataContext, _vm.Skills!.CurrentFolder);
    }

    [Fact]
    public void CustomizeFromFactory_StartsFromTheTwoColumnsOnScreen()
    {
        Open(1320, 820);
        _vm.OpenSettingsCommand.Execute(null);
        Spin(300);
        var settings = _vm.Settings!;
        settings.SelectSectionCommand.Execute(SettingsSection.Dashboard);
        Spin(300);

        settings.CustomizeDashboardLayoutCommand.Execute(null);
        Spin(300);

        var columns = settings.DashboardSections.Where(section => section.IsVisible).Select(section => section.GridColumn).Distinct();
        Assert.Equal([0, 4], columns.Order());
    }

    [Fact]
    public void WidgetPreview_KeepsTheIconInsideItsTile()
    {
        Open(980, 620);
        _vm.OpenSettingsCommand.Execute(null);
        Spin(300);
        var settings = _vm.Settings!;
        settings.SelectSectionCommand.Execute(SettingsSection.Dashboard);
        Spin(300);
        settings.OpenDashboardWidgetPreviewCommand.Execute(settings.DashboardSections[0].Key);
        Spin(400);
        _window.UpdateLayout();

        var tile = Shown<Border>().First(border => border.Classes.Contains("widget-icon-tile")
                                                   && border.GetVisualAncestors().OfType<Border>()
                                                       .Any(ancestor => ancestor.Classes.Contains("modal-card")));
        var icon = tile.GetVisualDescendants().OfType<Material.Icons.Avalonia.MaterialIcon>().First();

        Assert.True(InWindow(tile).Contains(InWindow(icon)), $"{InWindow(icon)} fuera de {InWindow(tile)}");
        settings.CloseDashboardWidgetPreviewCommand.Execute(null);
    }
}
