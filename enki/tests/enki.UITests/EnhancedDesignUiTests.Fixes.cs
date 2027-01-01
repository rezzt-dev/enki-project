using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Headless;
using enki.Controls;
using enki.Localization;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Material.Icons.Avalonia;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Fallos de la interfaz predeterminada que compartía o podía compartir la mejorada: se comprueban en las
/// dos, al tamaño mínimo de la ventana.</summary>
public sealed partial class EnhancedDesignUiTests
{
    public static TheoryData<InterfaceDesign, string, string, string, string?> FixCases() => new()
    {
        { InterfaceDesign.Default, "es-ES", "Dark", "Square", null },
        { InterfaceDesign.Default, "de-DE", "Light", "Square", null },
        { InterfaceDesign.Default, "fr-FR", "Dark", "Rounded", null },
        { InterfaceDesign.Default, "es-ES", "Dark", "Square", "high-contrast-dark" },
        { InterfaceDesign.Enhanced, "es-ES", "Dark", "Square", null },
        { InterfaceDesign.Enhanced, "de-DE", "Light", "Rounded", null },
    };

    private static string FixName(string name, InterfaceDesign design, string language, string theme, string corners,
        string? customTheme) =>
        $"fallo-{name}-{design}-{language}-{customTheme ?? theme}-{corners}".ToLowerInvariant();

    private static bool Overlap(Rect first, Rect second)
    {
        var shared = first.Intersect(second);
        return shared.Width > 0.5 && shared.Height > 0.5;
    }

    [Theory]
    [MemberData(nameof(FixCases))]
    public void EmptyFolder_NoticeSitsBelowTheParentCard(InterfaceDesign design, string language, string theme,
        string corners, string? customTheme)
    {
        Open(980, 620, language, theme, corners, customTheme, design: design, seed: vault =>
        {
            Directory.CreateDirectory(Path.Combine(vault, "Vacía"));
            Directory.CreateDirectory(Path.Combine(vault, ".enki", "skills", "Vacía"));
        });

        Show(AppPage.Files);
        _vm.Files!.OpenFolderCardCommand.Execute(_vm.Files.BrowserItems.OfType<FileFolderCardViewModel>()
            .Single(card => card.Name == "Vacía"));
        Spin(400);
        Capture(FixName("archivos", design, language, theme, corners, customTheme));
        AssertNoticeBelowParent("Files_FolderEmpty_Title",
            button => button.DataContext is FileFolderCardViewModel { IsParent: true });
        var import = Assert.Single(Shown<Button>(), button => button.Command == _vm.Files.ImportCommand
            && button.FindAncestorOfType<ItemsControl>() is null && NoticeOf("Files_FolderEmpty_Title")
                .GetVisualDescendants().Contains(button));
        AssertReachableByKeyboard(import);

        Show(AppPage.Skills);
        _vm.Skills!.OpenFolderCardCommand.Execute(_vm.Skills.BrowserItems.OfType<SkillFolderCardViewModel>()
            .Single(card => card.Name == "Vacía"));
        Spin(400);
        Capture(FixName("habilidades", design, language, theme, corners, customTheme));
        AssertNoticeBelowParent("Skills_FolderEmpty_Title",
            button => button.DataContext is SkillFolderCardViewModel { IsParent: true });
    }

    private Control NoticeOf(string titleKey)
    {
        var title = Assert.Single(Shown<TextBlock>(), text => text.Text == LocalizationService.Instance[titleKey]);
        return title.FindAncestorOfType<EmptyState>() ?? (Control)title.GetVisualParent()!;
    }

    private void AssertNoticeBelowParent(string titleKey, Predicate<Button> isParentCard)
    {
        _window.UpdateLayout();
        var card = Assert.Single(Shown<Button>(), isParentCard);
        var notice = NoticeOf(titleKey);
        Assert.False(Overlap(InWindow(card), InWindow(notice)),
            $"El aviso {InWindow(notice)} tapa la tarjeta «..» {InWindow(card)}");
        Assert.True(card.IsEffectivelyEnabled);
        Assert.True(card.Focusable);
    }

    /// <summary>Con el foco puesto, el botón queda dentro de la ventana aunque hubiera que desplazar.</summary>
    private void AssertReachableByKeyboard(Button button)
    {
        Assert.True(button.Focus(NavigationMethod.Tab));
        Spin(300);
        _window.UpdateLayout();
        var bounds = InWindow(button);
        Assert.InRange(bounds.Bottom, 0, _window.Bounds.Height);
        Assert.InRange(bounds.Right, 0, _window.Bounds.Width);
    }

    [Theory]
    [MemberData(nameof(FixCases))]
    public void CardDetail_LongDependenciesWrapInsideTheCard(InterfaceDesign design, string language, string theme,
        string corners, string? customTheme)
    {
        Open(980, 620, language, theme, corners, customTheme, design: design);
        Show(AppPage.Kanban);
        var card = _vm.Kanban!.Columns.SelectMany(column => column.Cards).First();
        string[] titles =
        [
            "Preparar el informe trimestral con todas las cifras revisadas y cerradas",
            "Confirmar con el equipo de diseño la versión definitiva de las maquetas",
            "Publicar las notas de la versión en los siete idiomas de la aplicación"
        ];
        card.SetDependencies(titles, titles);
        _vm.Kanban.OpenCardDetailCommand.Execute(card);
        Spin(600);
        _window.UpdateLayout();

        var texts = Shown<TextBlock>().Where(text => text.Classes.Contains("dependency-text")).ToList();
        Assert.Equal(2, texts.Count);
        texts[^1].BringIntoView();
        Capture(FixName("dependencias", design, language, theme, corners, customTheme));
        Assert.All(texts, text =>
        {
            var sheet = InWindow(text.GetVisualAncestors().OfType<Border>()
                .First(border => border.Classes.Contains("card-detail")));
            Assert.True(InWindow(text).Right <= sheet.Right - 8, $"{InWindow(text)} se sale de {sheet}");
            var lines = text.TextLayout.TextLines;
            Assert.True(lines.Count > 1, "El texto no se ha partido en líneas");
            Assert.True(text.TextLayout.Width <= text.Bounds.Width + 0.5);

            var icon = Assert.Single(text.GetVisualParent()!.GetVisualDescendants().OfType<MaterialIcon>());
            var iconCentre = icon.TranslatePoint(new Point(0, icon.Bounds.Height / 2), text)!.Value.Y;
            Assert.InRange(iconCentre - lines[0].Height / 2, -2, 2);
            Assert.True(InWindow(icon).Right <= InWindow(text).Left);
        });
    }

    [Theory]
    [MemberData(nameof(FixCases))]
    public void ExternalConflict_EveryWayOutHasItsOwnPlace(InterfaceDesign design, string language, string theme,
        string corners, string? customTheme)
    {
        Open(980, 620, language, theme, corners, customTheme, design: design);
        OpenNote("Informe trimestral");
        var editor = _vm.Notes!.ActiveEditor!;
        editor.IsExternalConflictOpen = true;
        Spin(600);
        _window.UpdateLayout();

        Capture(FixName("conflicto", design, language, theme, corners, customTheme));
        var buttons = new System.Windows.Input.ICommand[]
        {
            editor.ToggleExternalDiffCommand, editor.LoadFromDiskCommand, editor.KeepMineCommand,
            editor.SaveMineAsCopyCommand
        }.Select(command => Assert.Single(Shown<Button>(), button => button.Command == command)).ToList();
        var sheet = InWindow(buttons[0].GetVisualAncestors().OfType<Border>()
            .First(border => border.Classes.Contains("modal-card")));

        Assert.All(buttons, button =>
        {
            var bounds = InWindow(button);
            Assert.InRange(bounds.Left, sheet.Left, sheet.Right);
            Assert.InRange(bounds.Right, sheet.Left, sheet.Right);
            Assert.InRange(bounds.Bottom, sheet.Top, sheet.Bottom);
            Assert.True(button.Bounds.Width >= button.DesiredSize.Width - button.Margin.Left - button.Margin.Right - 0.5);
            Assert.True(button.Focusable && button.IsEffectivelyEnabled);
        });
        // Lo seguro primero y lo que confirma al final, que es también el orden del tabulador.
        Assert.Equal(
            new[] { buttons[0], buttons[3], buttons[1], buttons[2] },
            buttons[0].GetVisualParent()!.GetVisualChildren().OfType<Button>());
        for (var i = 0; i < buttons.Count; i++)
            for (var j = i + 1; j < buttons.Count; j++)
                Assert.False(Overlap(InWindow(buttons[i]), InWindow(buttons[j])),
                    $"Los botones {i} {InWindow(buttons[i])} y {j} {InWindow(buttons[j])} se montan");
        editor.IsExternalConflictOpen = false;
    }

    [Theory]
    [InlineData(InterfaceDesign.Default, "", "Dark", "es-ES")]
    [InlineData(InterfaceDesign.Default, "es-ES", "Light", "es-ES")]
    [InlineData(InterfaceDesign.Default, "de-DE", "Dark", "de-DE")]
    [InlineData(InterfaceDesign.Default, "fr-FR", "Light", "fr-FR")]
    [InlineData(InterfaceDesign.Enhanced, "", "Dark", "es-ES")]
    [InlineData(InterfaceDesign.Enhanced, "es-ES", "Light", "es-ES")]
    public void FirstRun_ShowsOnlyTheWindowButtons_AndNoShortcutOpensAPanel(InterfaceDesign design, string language,
        string theme, string culture)
    {
        LocalizationService.Instance.SetLanguage(culture);
        var settings = new SettingsService(_directory);
        settings.Settings.Language = language;
        settings.Settings.Theme = theme;
        settings.Settings.InterfaceDesign = design.ToString();
        settings.Settings.UseCustomTitleBar = true;
        settings.Settings.ShowWindowControls = true;
        settings.Save();
        Application.Current!.RequestedThemeVariant = theme == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
        InterfaceDesignService.Apply(design);
        _window = new MainWindow(settings) { Width = 980, Height = 620 };
        _window.Show();
        Spin(300);
        var overlay = _window.FindControl<StartupScreen>("StartupOverlay")!;
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while ((overlay.IsVisible || _window.DataContext is null) && DateTime.UtcNow < deadline) Spin(100);
        Spin(300);
        _vm = Assert.IsType<MainWindowViewModel>(_window.DataContext);
        _window.UpdateLayout();
        Assert.True(_vm.LanguageSetup is not null || _vm.VaultSetup is not null);
        Capture($"fallo-primer-uso-{design}-{(language.Length == 0 ? "idioma" : "almacen-" + language)}-{theme}".ToLowerInvariant());

        var bar = Assert.Single(_window.GetVisualDescendants().OfType<TitleBarView>());
        var actions = bar.FindControl<StackPanel>("TitleActions")!;
        var windowButtons = actions.Children.OfType<Button>().ToList();
        var contentButtons = actions.Children.OfType<Grid>()
            .SelectMany(grid => grid.Children.OfType<Button>()).ToList();
        Assert.Equal(3, windowButtons.Count);
        Assert.All(windowButtons, button => Assert.True(button.IsEffectivelyVisible));
        Assert.NotEmpty(contentButtons);
        Assert.All(contentButtons, button => Assert.False(button.IsEffectivelyVisible, button.Name));

        foreach (var id in new[]
                 {
                     ShortcutIds.GlobalSearch, ShortcutIds.QuickSwitcher, ShortcutIds.CommandPalette,
                     ShortcutIds.QuickCapture, ShortcutIds.ToggleAssistantPanel
                 })
        {
            var gesture = ShortcutRegistry.GetGesture(id);
            _window.KeyPress(gesture.Key, (RawInputModifiers)gesture.KeyModifiers, PhysicalKey.None, null);
            Spin(100);
        }
        Assert.False(_vm.GlobalSearch.IsOpen);
        Assert.False(_vm.QuickSwitcher.IsOpen);
        Assert.False(_vm.CommandPalette.IsOpen);
        Assert.False(_vm.IsAssistantPanelOpen);
        Assert.Null(typeof(MainWindow)
            .GetField("_quickCaptureWindow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(_window));

        // Al terminar la configuración las acciones vuelven, cada una con su propia condición.
        _vm.LanguageSetup = null;
        _vm.VaultSetup = null;
        Spin(200);
        _window.UpdateLayout();
        Assert.True(actions.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Name == "GlobalSearchTrigger").IsEffectivelyVisible);
        Assert.Equal(_vm.AssistantPanelEnabled, actions.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Name == "AssistantTrigger").IsEffectivelyVisible);
    }
}
