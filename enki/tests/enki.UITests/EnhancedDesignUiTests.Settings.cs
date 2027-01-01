using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using enki.Controls;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Ajustes (fase 7b) en la mejorada.</summary>
public sealed partial class EnhancedDesignUiTests
{
    private EnhancedSettingsView ShowSettings(SettingsSection section)
    {
        if (_vm.CurrentPage is not SettingsViewModel) _vm.OpenSettingsCommand.Execute(null);
        _vm.Settings!.SelectSectionCommand.Execute(section);
        Spin(350);
        _window.UpdateLayout();
        return Assert.Single(Shown<EnhancedSettingsView>());
    }

    private static ScrollViewer ContentScroll(EnhancedSettingsView view) =>
        view.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Name == "SettingsContentScroll");

    private static StackPanel ContentOf(EnhancedSettingsView view) => (StackPanel)ContentScroll(view).Content!;

    private ToggleSwitch SettingsToggle(string resourceKey) => Assert.Single(Shown<ToggleSwitch>(),
        t => AutomationProperties.GetName(t) == enki.Localization.LocalizationService.Instance[resourceKey]);

    [Fact]
    public void Settings_HasANarrowNavigation_ACentredColumnAndSectionsWithoutCards()
    {
        Open(1320, 820);
        var view = ShowSettings(SettingsSection.General);

        var header = Assert.Single(Shown<Border>(), b => b.Classes.Contains("section-header"));
        Assert.Equal(48, header.Bounds.Height);
        var nav = Assert.Single(Shown<Border>(), b => b.Classes.Contains("settings-nav-header"));
        Assert.Equal(48, nav.Bounds.Height);
        Assert.InRange(nav.Bounds.Width, 238, 240);

        var content = ContentOf(view);
        Assert.Equal(640, content.Bounds.Width);
        var scroll = InWindow(ContentScroll(view));
        var column = InWindow(content);
        Assert.InRange((column.Left - scroll.Left) - (scroll.Right - column.Right), -16, 16);

        var cards = Shown<Border>().Where(b => b.Classes.Contains("settings-section")).ToList();
        Assert.NotEmpty(cards);
        Assert.All(cards, card => Assert.Equal(new Thickness(0, 1, 0, 0), card.BorderThickness));
    }

    [Fact]
    public void Settings_TogglesFillTheirRow_AndAnswerToTheLabelAndTheKeyboard()
    {
        Open(1320, 820);
        ShowSettings(SettingsSection.Vault);
        var toggle = SettingsToggle("Settings_General_DangerZone_ConfirmBeforeDelete_Label");
        Assert.Contains("row", toggle.Classes);
        Assert.Equal(640, toggle.Bounds.Width);

        var before = _vm.Settings!.ConfirmBeforeDelete;
        var label = ((Visual)toggle.Content!).GetVisualDescendants().OfType<TextBlock>().First();
        var point = InWindow(label).TopLeft + new Point(4, 4);
        _window.MouseDown(point, MouseButton.Left);
        _window.MouseUp(point, MouseButton.Left);
        Spin(300);
        Assert.Equal(!before, _vm.Settings.ConfirmBeforeDelete);

        toggle.Focus(NavigationMethod.Tab);
        Press(Key.Space, PhysicalKey.Space);
        Assert.Equal(before, _vm.Settings.ConfirmBeforeDelete);
    }

    [Theory]
    [InlineData(1320, false)]
    [InlineData(980, true)]
    public void Settings_ASelectorGoesRightOfItsName_OrBelowWhenItDoesNotFit(int width, bool below)
    {
        Open(width, 820);
        ShowSettings(SettingsSection.Calendar);
        var month = Assert.Single(Shown<RadioButton>(), r => r.GroupName == "CalendarDefaultView" && r.IsChecked == true);
        var selector = (Control)month.Parent!;
        var caption = ((Grid)selector.Parent!).Children[0];
        if (below) Assert.True(InWindow(selector).Top >= InWindow(caption).Bottom);
        else Assert.True(InWindow(selector).Left >= InWindow(caption).Right);
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void Settings_AtTheMinimumWindow_NothingOverflowsInAnySection(string language)
    {
        Open(980, 620, language);
        var failures = new List<string>();
        foreach (var section in Enum.GetValues<SettingsSection>())
        {
            var content = ContentOf(ShowSettings(section));
            var limit = content.Bounds.Width + 1;
            foreach (var control in content.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible
                         && c is TextBlock or Button or ToggleSwitch or RadioButton or ComboBox or NumericUpDown or TextBox))
            {
                var left = control.TranslatePoint(default, content)!.Value.X;
                if (left < -1 || left + control.Bounds.Width > limit)
                    failures.Add($"{section}: {control.GetType().Name} {(control as TextBlock)?.Text} {left}+{control.Bounds.Width}>{limit}");
            }

            // Las filas de la barra lateral: ningún control pisa a otro.
            foreach (var row in content.GetVisualDescendants().OfType<Border>()
                         .Where(b => b.IsEffectivelyVisible && b.Classes.Contains("dashboard-section-row")))
            {
                var parts = row.GetVisualDescendants().OfType<Control>()
                    .Where(c => c.IsEffectivelyVisible && c is TextBox or Button or ToggleSwitch)
                    .Select(InWindow).ToList();
                for (var i = 0; i < parts.Count; i++)
                    for (var j = i + 1; j < parts.Count; j++)
                        if (parts[i].Deflate(1).Intersects(parts[j].Deflate(1)))
                            failures.Add($"{section}: {parts[i]} pisa {parts[j]}");
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures.Distinct().Take(20)));
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void Settings_AtTheMinimumWindow_BothEditorsShowEveryControl(string language)
    {
        Open(980, 620, language);
        ShowSettings(SettingsSection.Appearance);
        _vm.Settings!.CreateThemeCommand.Execute(null);
        Spin(500);
        var themeEditor = Assert.Single(Shown<ThemeEditorView>());
        AssertInside(themeEditor);
        // El código de cada color se lee entero.
        var codes = themeEditor.GetVisualDescendants().OfType<TextBox>()
            .Where(t => t.IsEffectivelyVisible && t.Text?.StartsWith('#') == true).ToList();
        Assert.NotEmpty(codes);
        Assert.All(codes, code =>
        {
            var scroll = code.GetVisualDescendants().OfType<ScrollViewer>().First();
            Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5,
                $"{code.Text}: {scroll.Extent.Width} > {scroll.Viewport.Width}");
        });

        ShowSettings(SettingsSection.Dashboard);
        _vm.Settings.CustomizeDashboardLayoutCommand.Execute(null);
        Spin(500);
        AssertInside(Assert.Single(Shown<DashboardGridEditor>()));
    }

    private static void AssertInside(Control host)
    {
        var outside = host.GetVisualDescendants().OfType<Control>()
            .Where(c => c.IsEffectivelyVisible && c is Button or TextBox or NumericUpDown)
            .Where(c => c.TranslatePoint(default, host) is { } at && (at.X < -1 || at.X + c.Bounds.Width > host.Bounds.Width + 1))
            .Select(c => $"{c.GetType().Name} {c.Name}: {c.TranslatePoint(default, host)!.Value.X}+{c.Bounds.Width}>{host.Bounds.Width}");
        Assert.Empty(outside);
    }

    [Fact]
    public void Settings_ResetButtonsCloseTheirSection_AndSearchStillFindsThem()
    {
        Open(1320, 2400);
        ShowSettings(SettingsSection.Shortcuts);
        var reset = Assert.Single(Shown<Button>(), b => b.Command == _vm.Settings!.ResetAllShortcutsCommand);
        var captures = Shown<Border>().Where(b => b.Classes.Contains("shortcut-capture")).ToList();
        Assert.All(captures, capture => Assert.True(InWindow(reset).Top > InWindow(capture).Bottom));

        ShowSettings(SettingsSection.Dashboard);
        var dashboardReset = Assert.Single(Shown<Button>(), b => b.Command == _vm.Settings!.ResetDashboardLayoutCommand);
        Assert.All(Shown<Border>().Where(b => b.Classes.Contains("dashboard-catalog-card")),
            card => Assert.True(InWindow(dashboardReset).Top > InWindow(card).Bottom));

        _vm.Settings!.SearchText = enki.Localization.LocalizationService.Instance["Settings_Shortcuts_ResetAllButton"];
        Spin(400);
        Assert.Single(Shown<Button>(), b => b.Command == _vm.Settings.ResetAllShortcutsCommand);
        Assert.Contains(Shown<TextBlock>(), t => t.Classes.Contains("settings-heading"));
    }

    [Fact]
    public void Settings_HomeMiniature_FollowsTheFactoryColumnsAndThenTheOwnLayout()
    {
        Open(1320, 2400);
        ShowSettings(SettingsSection.Dashboard);
        var miniature = Assert.Single(Shown<EnhancedDashboardMiniature>());
        List<string> Cards() => miniature.GetVisualDescendants().OfType<Border>()
            .Where(b => b.IsEffectivelyVisible && b.Classes.Contains("mini-card")).Select(b => (string)b.Tag!).ToList();

        var visible = _vm.Settings!.DashboardSections.Where(s => s.IsVisible).Select(s => s.Key).ToHashSet();
        Assert.True(_vm.Settings.IsFactoryDashboard);
        Assert.Equal(DashboardLayoutEngine.FactoryLeadOrder.Concat(DashboardLayoutEngine.FactoryAsideOrder)
            .Where(visible.Contains), Cards());

        _vm.Settings.ToggleDashboardSectionVisibilityCommand.Execute("Vault");
        Spin(400);
        Assert.False(_vm.Settings.IsFactoryDashboard);
        Assert.DoesNotContain("Vault", Cards());
        Assert.Equal(visible.Count - 1, Cards().Count);
    }

    [Theory]
    [InlineData("es-ES", "Dark", 1320, 2400)]
    [InlineData("es-ES", "Light", 980, 620)]
    [InlineData("de-DE", "Dark", 980, 2400)]
    public void Settings_Capture(string language, string theme, int width, int height)
    {
        Open(width, height, language, theme);
        foreach (var section in Enum.GetValues<SettingsSection>())
        {
            ShowSettings(section);
            Capture($"ajustes-{section.ToString().ToLowerInvariant()}-{theme.ToLowerInvariant()}-{width}x{height}-{language}");
        }
    }

    [Theory]
    [InlineData("Dark", "Rounded", null)]
    [InlineData("Dark", "Square", "high-contrast-dark")]
    [InlineData("Light", "Square", "high-contrast-light")]
    public void Settings_LooksAndEditors_Capture(string theme, string corners, string? customTheme)
    {
        // Solo para mirar: sin carpeta de capturas no hay nada que comprobar aquí.
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is null) return;
        Open(980, 900, "fr-FR", theme, corners, customTheme);
        var name = (customTheme ?? $"{theme}-{corners}").ToLowerInvariant();
        foreach (var section in new[] { SettingsSection.Appearance, SettingsSection.Maintenance, SettingsSection.Dashboard })
        {
            ShowSettings(section);
            Capture($"aspecto-{name}-{section.ToString().ToLowerInvariant()}");
        }

        var view = ShowSettings(SettingsSection.Appearance);
        _vm.Settings!.CreateThemeCommand.Execute(null);
        Spin(500);
        Assert.Single(Shown<ThemeEditorView>()).BringIntoView();
        Spin(300);
        Capture($"aspecto-{name}-editor-temas");

        view = ShowSettings(SettingsSection.Dashboard);
        _vm.Settings.CustomizeDashboardLayoutCommand.Execute(null);
        Spin(500);
        Assert.Single(Shown<DashboardGridEditor>()).BringIntoView();
        Spin(300);
        Capture($"aspecto-{name}-editor-rejilla");
    }
}
