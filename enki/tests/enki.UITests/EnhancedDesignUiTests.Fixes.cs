using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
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
        AssertWholeWithoutScrolling("Files_FolderEmpty_Title",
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
        AssertWholeWithoutScrolling("Skills_FolderEmpty_Title",
            button => button.DataContext is SkillFolderCardViewModel { IsParent: true });
    }

    private void AssertWholeWithoutScrolling(string titleKey, Predicate<Button> isParentCard)
    {
        var card = Assert.Single(Shown<Button>(), isParentCard);
        var notice = NoticeOf(titleKey);
        var scroll = notice.FindAncestorOfType<ScrollViewer>()!;
        var view = InWindow(scroll);
        Assert.Equal(0, scroll.Offset.Y);
        Assert.All(new[] { InWindow(card), InWindow(notice) }, bounds =>
        {
            Assert.True(bounds.Top >= view.Top - 0.5 && bounds.Bottom <= view.Bottom + 0.5,
                $"{bounds} no se ve entero en {view}");
        });
    }

    [Fact]
    public void EmptyFolder_CompactParentCardStillGoesUp_AndGrowsBackWithRoom()
    {
        Open(980, 620, design: InterfaceDesign.Default,
            seed: vault => Directory.CreateDirectory(Path.Combine(vault, "Vacía")));
        Show(AppPage.Files);
        void Enter() => _vm.Files!.OpenFolderCardCommand.Execute(_vm.Files.BrowserItems
            .OfType<FileFolderCardViewModel>().Single(card => card.Name == "Vacía"));
        Button Parent() => Assert.Single(Shown<Button>(),
            button => button.DataContext is FileFolderCardViewModel { IsParent: true });

        Enter();
        Spin(400);
        var compact = Parent().Bounds.Height;

        _window.Height = 820;
        _window.Width = 1320;
        Spin(400);
        Assert.True(Parent().Bounds.Height > compact + 20, $"{Parent().Bounds.Height} frente a {compact}");

        _window.Height = 620;
        _window.Width = 980;
        Spin(400);
        Assert.Equal(compact, Parent().Bounds.Height);

        Assert.True(Parent().Focus(NavigationMethod.Tab));
        Press(Key.Enter);
        Assert.DoesNotContain(_vm.Files!.BrowserItems.OfType<FileFolderCardViewModel>(), card => card.IsParent);
    }

    [Theory]
    [MemberData(nameof(FixCases))]
    public void AssistantWelcome_ComposerIsWholeWithoutScrolling(InterfaceDesign design, string language, string theme,
        string corners, string? customTheme)
    {
        Open(980, 620, language, theme, corners, customTheme, design: design,
            configure: settings => UseFakeCli(settings));
        ShowWelcome();
        Capture(FixName("compositor", design, language, theme, corners, customTheme));

        var surface = Assert.Single(Shown<Border>(), border => border.Name == "ComposerSurface");
        var scroll = surface.FindAncestorOfType<ScrollViewer>(includeSelf: false)!;
        while (scroll.FindAncestorOfType<AssistantWelcomeView>() is null
               && !scroll.GetVisualDescendants().OfType<AssistantWelcomeView>().Any())
            scroll = scroll.FindAncestorOfType<ScrollViewer>()!;
        Assert.Equal(0, scroll.Offset.Y);
        Assert.True(InWindow(surface).Bottom <= InWindow(scroll).Bottom + 0.5,
            $"El compositor {InWindow(surface)} sigue bajo el borde de {InWindow(scroll)}");
        Assert.True(InWindow(surface).Top >= InWindow(scroll).Top - 0.5);
    }

    [Fact]
    public void AssistantWelcome_KeepsTheMarkWhenThereIsRoom()
    {
        Open(1320, 820, "de-DE", design: InterfaceDesign.Default, configure: settings => UseFakeCli(settings));
        ShowWelcome();

        Assert.Single(Shown<Border>(), border => border.Name == "WelcomeMark");
    }

    private void ShowWelcome()
    {
        Show(AppPage.Assistant);
        var assistant = _vm.Assistant!;
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((!assistant.Cli.IsKnown || assistant.Cli.IsChecking) && DateTime.UtcNow < deadline) Spin(100);
        Spin(600);
        _window.UpdateLayout();
    }

    [Theory]
    [InlineData("ComposerHelpTrigger")]
    [InlineData("AttachNoteTrigger")]
    [InlineData("SkillTrigger")]
    [InlineData("AgentTrigger")]
    [InlineData("ScopeTrigger")]
    [InlineData("PersonaTrigger")]
    [InlineData("EffortTrigger")]
    public void AssistantPopup_TakesTheFocus_AndEscapeGivesItBack(string name)
    {
        Open(1320, 820, design: InterfaceDesign.Default, configure: settings => UseFakeCli(settings));
        ShowWelcome();
        var trigger = Assert.Single(Shown<Button>(), button => button.Name == name);
        Assert.True(trigger.Focus(NavigationMethod.Tab));

        Press(Key.Enter);
        var popup = Assert.Single(_window.GetLogicalDescendants().OfType<Popup>(),
            candidate => candidate.IsOpen && ReferenceEquals(candidate.PlacementTarget, trigger));
        var content = popup.Child!;
        var focused = Assert.IsAssignableFrom<Visual>(
            TopLevel.GetTopLevel(content)!.FocusManager!.GetFocusedElement());
        Assert.True(focused.GetSelfAndVisualAncestors().Contains(content), $"El foco se quedó en {focused}");

        Press(Key.Escape);
        Assert.False(popup.IsOpen);
        Assert.Same(trigger, Focused);
    }

    [Theory]
    [InlineData(AppPage.Files)]
    [InlineData(AppPage.Notes)]
    [InlineData(AppPage.Skills)]
    public void FolderRow_InTheDefaultDesign_IsReachedWithTab_AndEnterOpensIt(AppPage page)
    {
        Open(1320, 820, design: InterfaceDesign.Default, seed: vault =>
        {
            Directory.CreateDirectory(Path.Combine(vault, "Escritura"));
            Directory.CreateDirectory(Path.Combine(vault, ".enki", "skills", "Escritura"));
        });
        Show(page);
        bool IsTheFolder(object? element) => element is Border border && border.Classes.Contains("folder-row")
            && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == "Escritura");

        // La fila se busca por dónde llega el foco y no de antemano: la lista puede rehacerse al acabar de cargar.
        Assert.True(Shown<TextBox>().First().Focus(NavigationMethod.Tab));
        for (var step = 0; step < 120 && !IsTheFolder(Focused); step++) Press(Key.Tab, PhysicalKey.Tab);
        Assert.True(IsTheFolder(Focused), $"Tab no llegó a la carpeta: el foco acabó en {Focused}");
        var row = (Border)Focused!;
        Capture($"fallo-fila-carpeta-{page}".ToLowerInvariant());

        Press(Key.Enter);
        Assert.Same(row.DataContext, CurrentFolderOf(page));
    }

    private object? CurrentFolderOf(AppPage page) => page switch
    {
        AppPage.Files => _vm.Files!.CurrentFolder,
        AppPage.Skills => _vm.Skills!.CurrentFolder,
        _ => _vm.Notes!.CurrentFolder
    };

    [Theory]
    [MemberData(nameof(FixCases))]
    public void CollapsedSidebar_VaultButtonSharesTheAxisOfTheSections(InterfaceDesign design, string language,
        string theme, string corners, string? customTheme)
    {
        Open(980, 620, language, theme, corners, customTheme, design: design);
        if (_vm.IsSidebarShownExpanded) _vm.ToggleSidebarCommand.Execute(null);
        Spin(600);
        _window.UpdateLayout();
        Capture(FixName("barra-plegada", design, language, theme, corners, customTheme));

        var buttons = Shown<Button>().Where(button => button.Classes.Contains("nav-item")).ToList();
        var vault = Assert.Single(buttons, button => button.Name == "VaultSwitcherTrigger");
        var section = buttons.First(button => button.Name is null);
        double IconAxis(Button button)
        {
            var icon = InWindow(button.GetVisualDescendants().OfType<MaterialIcon>()
                .First(icon => icon.IsEffectivelyVisible));
            return icon.X + icon.Width / 2;
        }

        Assert.Equal(IconAxis(section), IconAxis(vault), 0.5);
        // Y la caja del botón, la misma que la de una sección.
        Assert.Equal(InWindow(section).Left, InWindow(vault).Left, 0.5);
        Assert.Equal(InWindow(section).Width, InWindow(vault).Width, 0.5);
    }

    [Fact]
    public void ClosedWindows_AreReleased()
    {
        // Dos seguidas: la última puede seguir colgando de una operación pendiente del hilo de interfaz.
        var first = OpenAndCloseWindow();
        OpenAndCloseWindow();
        for (var i = 0; i < 10 && first.IsAlive; i++)
        {
            Spin(200);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        Assert.False(first.IsAlive, "La ventana cerrada sigue en memoria");
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private WeakReference OpenAndCloseWindow()
    {
        Open(980, 620);
        Show(AppPage.Calendar);
        var reference = new WeakReference(_window);
        CloseWindow();
        _window = null!;
        _vm = null!;
        return reference;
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
        // La interfaz predeterminada rotula los botones en mayúsculas: los cuatro por igual.
        if (design == InterfaceDesign.Default)
            Assert.All(buttons, button => Assert.All(
                button.GetVisualDescendants().OfType<TextBlock>().Where(text => !string.IsNullOrEmpty(text.Text)),
                text => Assert.Equal(text.Text!.ToUpper(), text.Text, StringComparer.CurrentCulture)));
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
        HeadlessApp.PostToDispatcher();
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

    [Theory]
    [InlineData(InterfaceDesign.Default)]
    [InlineData(InterfaceDesign.Enhanced)]
    public void QuickSwitcher_TakesTheFocusWhenItOpens(InterfaceDesign design)
    {
        Open(1280, 800, design: design);

        _vm.OpenQuickSwitcher();
        Spin(300);

        var field = Assert.IsAssignableFrom<TextBox>(Focused);
        field.Text = "x";
        Assert.Equal("x", _vm.QuickSwitcher.SearchText);
    }
}
