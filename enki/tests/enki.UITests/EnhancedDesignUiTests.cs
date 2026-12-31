using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using AvaloniaEdit;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>El marco y el editor de la interfaz mejorada sobre la ventana real: que quepan a 980 × 620 (también en
/// alemán y francés), que la barra de formato sea de una fila, que la barra lateral no se desplace a 820 px de
/// alto y que todo lo que la predeterminada ofrecía siga al alcance. Con <c>ENKI_UI_AUDIT=&lt;carpeta&gt;</c> y
/// Skia real guarda además las capturas. Usa un almacén y un perfil desechables.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class EnhancedDesignUiTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"enki-enhanced-{Guid.NewGuid():N}");
    private readonly IsolatedUserProfile _profile;
    private readonly UiContext _context;
    private readonly bool _wasFirstInstance = SingleInstanceGuard.IsFirstInstance;
    private readonly string _previousCulture = enki.Localization.LocalizationService.Instance.CurrentCulture.Name;
    private readonly Avalonia.Styling.ThemeVariant? _previousVariant;
    private MainWindow _window = null!;
    private MainWindowViewModel _vm = null!;

    public EnhancedDesignUiTests()
    {
        HeadlessApp.EnsureInitialized();
        _previousVariant = Application.Current!.RequestedThemeVariant;
        _profile = new IsolatedUserProfile(_directory);
        _context = new UiContext();
        typeof(SingleInstanceGuard).GetProperty(nameof(SingleInstanceGuard.IsFirstInstance))!.SetValue(null, true);
    }

    public void Dispose()
    {
        _window?.Close();
        Spin(100);
        ShapeService.Apply(CornerStyle.Square);
        InterfaceDesignService.Apply(InterfaceDesign.Default);
        Application.Current!.RequestedThemeVariant = _previousVariant;
        typeof(SingleInstanceGuard).GetProperty(nameof(SingleInstanceGuard.IsFirstInstance))!.SetValue(null, _wasFirstInstance);
        enki.Localization.LocalizationService.Instance.SetLanguage(_previousCulture);
        _context.Dispose();
        _profile.Dispose();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }

    private void Open(int width, int height, string language = "es-ES", string theme = "Dark",
        string corners = "Square", string? customTheme = null, string notesView = "Full", Action<string>? seed = null)
    {
        enki.Localization.LocalizationService.Instance.SetLanguage(language);
        var settings = new SettingsService(_directory);
        settings.Settings.Language = language;
        settings.Settings.Theme = theme;
        settings.Settings.UseSubtleAnimations = true;
        settings.Settings.InterfaceDesign = nameof(InterfaceDesign.Enhanced);
        settings.Settings.InterfaceCornerStyle = corners;
        settings.Settings.ActiveCustomThemeId = customTheme;
        settings.Settings.NotesViewMode = notesView;
        settings.Settings.VaultPath = Path.Combine(_directory, "vault");
        // Con todas las secciones a la vista: es el caso más alto de la barra lateral.
        settings.Settings.Ai.Enabled = true;
        settings.Settings.SkillsPanelEnabled = true;
        SeedVault(settings.Settings.VaultPath);
        File.WriteAllText(Path.Combine(settings.Settings.VaultPath, "Informe trimestral.md"),
            "Objetivos del trimestre y lo que queda por cerrar antes de la revisión.\n\n## Pendiente\n\n- [ ] Cifras\n");
        seed?.Invoke(settings.Settings.VaultPath);
        settings.Save();

        Application.Current!.RequestedThemeVariant = theme == "Light"
            ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
        ShapeService.Apply(ShapeService.Parse(corners));
        InterfaceDesignService.Apply(InterfaceDesign.Enhanced);
        _window = new MainWindow(settings) { Width = width, Height = height };
        _window.Show();
        Spin(300);
        var overlay = _window.FindControl<StartupScreen>("StartupOverlay")!;
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while ((overlay.IsVisible || _window.DataContext is null) && DateTime.UtcNow < deadline) Spin(100);
        _vm = Assert.IsType<MainWindowViewModel>(_window.DataContext);
        Spin(300);
    }

    private void OpenNote(string title)
    {
        _vm.NavigateCommand.Execute(AppPage.Notes);
        _vm.Notes!.OpenNote(_vm.Notes.Notes.First(card => Path.GetFileNameWithoutExtension(card.Note.FullPath) == title).Note);
        Spin(500);
        _window.UpdateLayout();
    }

    private IEnumerable<T> Shown<T>() where T : Control =>
        _window.GetVisualDescendants().OfType<T>().Where(control => control.IsEffectivelyVisible);

    private EnhancedEditorView Editor => Assert.Single(Shown<EnhancedEditorView>());

    private Rect InWindow(Control control) => new(control.TranslatePoint(default, _window)!.Value, control.Bounds.Size);

    [Theory]
    [InlineData("es-ES")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void Editor_AtTheMinimumWindow_FitsInOneRowAndKeepsTheHeaderUnder100(string language)
    {
        Open(980, 620, language);
        OpenNote("Informe trimestral");
        var editor = Editor;
        var bar = Assert.Single(editor.GetVisualDescendants().OfType<EnhancedEditorBar>());
        var text = editor.FindControl<TextEditor>("Editor")!;
        var strip = Assert.Single(Shown<EnhancedTopStrip>());

        // Pestañas, barra y fila de datos, sin contar la franja. El propietario pidió 8 px de aire sobre el nombre
        // (antes, menos de 100): salen del margen superior del texto, que sigue empezando donde empezaba.
        var above = InWindow(text).Top - InWindow(strip).Bottom;
        Assert.InRange(above, 1, 107.5);
        Assert.InRange(above + text.Padding.Top, 1, 115.5);
        // Toda la zona de escritura va con el color de los campos.
        Assert.True(Application.Current!.TryFindResource("InputBackgroundColor", Application.Current!.ActualThemeVariant, out var surface));
        Assert.Equal((Color)surface!,
            Assert.IsAssignableFrom<ISolidColorBrush>(editor.FindControl<Border>("EditorBorder")!.Background).Color);

        // Una sola fila, y nada de la barra se sale de ella.
        var buttons = bar.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToList();
        Assert.All(buttons, button => Assert.InRange(InWindow(button).Right, 0, InWindow(bar).Right + 0.5));
        Assert.Single(buttons.Select(button => Math.Round(InWindow(button).Center.Y)).Distinct());
        var viewport = bar.FindControl<Panel>("FormatViewport")!;
        var row = bar.FindControl<StackPanel>("FormatRow")!;
        Assert.InRange(row.Bounds.Width, 1, viewport.Bounds.Width + 0.5);

        // Lo que no cabe está en «⋯», no perdido.
        var overflow = bar.FindControl<Button>("OverflowButton")!;
        Assert.True(overflow.IsVisible);
        var hidden = bar.FindControl<WrapPanel>("OverflowPanel")!;
        Assert.Equal(FormatControls, row.Children.Count - 1 + hidden.Children.Count);

        // El estado de guardado se ve y se explica.
        var status = editor.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "SaveStatusLabel");
        Assert.True(status.IsEffectivelyVisible);
        Assert.False(string.IsNullOrWhiteSpace(status.Text));
        Capture($"editor-980x620-{language}");
    }

    // Cinco botones de plegar grupo y las 25 acciones de la barra predeterminada.
    private const int FormatControls = 30;

    [Fact]
    public void Editor_TableToolsOpenFromTheOverflow()
    {
        Open(980, 620);
        OpenNote("Informe trimestral");
        var bar = Assert.Single(Editor.GetVisualDescendants().OfType<EnhancedEditorBar>());
        var overflow = bar.FindControl<Button>("OverflowButton")!;
        var popup = bar.FindControl<Popup>("OverflowPopup")!;
        overflow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Spin(300);
        var table = Editor.FindControl<Button>("TableToolsButton")!;
        Assert.True(table.IsEffectivelyVisible);

        table.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Spin(300);

        Assert.True(popup.IsOpen);
        Assert.True(_vm.Notes!.ActiveEditor!.ContentTools.IsTableOpen);
        var tableTools = Editor.FindControl<Popup>("TableToolsPopup")!;
        Assert.True(tableTools.IsOpen);
        Capture("editor-980x620-tablas");

        // Pulsar con el ratón dentro del desplegable de tablas no cierra ninguno de los dos.
        var inside = (Control)tableTools.Child!;
        var point = inside.TranslatePoint(new Point(4, 4), _window)!.Value;
        _window.MouseDown(point, MouseButton.Left);
        _window.MouseUp(point, MouseButton.Left);
        Spin(300);
        Assert.True(popup.IsOpen);
        Assert.True(tableTools.IsOpen);

        // Una acción normal cierra «⋯».
        _vm.Notes.ActiveEditor.ContentTools.IsTableOpen = false;
        var rule = bar.FindControl<WrapPanel>("OverflowPanel")!.Children.OfType<Button>().Last();
        rule.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Spin(300);
        Assert.False(popup.IsOpen);
    }

    [Fact]
    public void Editor_DoesNotRepeatTheTitle_AndRenameShowsIt()
    {
        Open(1320, 820);
        OpenNote("Bienvenida");
        var title = Editor.GetLogicalDescendants().OfType<TextBox>()
            .Single(box => box.Classes.Contains("title-edit"));
        var heading = _vm.Notes!.ActiveEditor!.Document.Text.TrimStart().StartsWith("# Bienvenida", StringComparison.Ordinal);
        Assert.Equal(!heading, title.IsVisible);
        Assert.True(Application.Current!.TryFindResource("FontSizeSubtitle", out var subtitle));
        Assert.Equal((double)subtitle!, title.FontSize);
        Capture("editor-1320x820");

        OpenNote("Informe trimestral");
        Assert.True(title.IsVisible);
        var text = Editor.FindControl<TextEditor>("Editor")!;
        text.Document.Insert(0, "# Informe trimestral\n\n");
        Spin(100);
        Assert.False(title.IsVisible);

        var bar = Assert.Single(Editor.GetVisualDescendants().OfType<EnhancedEditorBar>());
        var rename = ((MenuFlyout)bar.FindControl<Button>("MoreButton")!.Flyout!).Items
            .OfType<MenuItem>().Single(item => item.Name == "RenameItem");
        rename.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Spin(300);
        Assert.True(title.IsVisible);
        Assert.True(title.IsKeyboardFocusWithin);
    }

    [Fact]
    public void Editor_MoreMenu_KeepsSaveExportAndDelete()
    {
        Open(980, 620);
        OpenNote("Informe trimestral");
        var bar = Assert.Single(Editor.GetVisualDescendants().OfType<EnhancedEditorBar>());
        var items = ((MenuFlyout)bar.FindControl<Button>("MoreButton")!.Flyout!).Items.OfType<MenuItem>().ToList();
        var more = bar.FindControl<Button>("MoreButton")!;
        more.Flyout!.ShowAt(more);
        Spin(300);

        var editor = _vm.Notes!.ActiveEditor!;
        Assert.Contains(items, item => item.Command == editor.SaveNowCommand);
        Assert.Contains(items, item => item.Command == editor.RequestDeleteCommand);
        var export = items.Single(item => item.Name == "ExportItem");
        Assert.Equal(
            new System.Windows.Input.ICommand?[] { editor.ExportAsPdfCommand, editor.ExportAsHtmlCommand, editor.ExportAsPngCommand },
            export.Items.OfType<MenuItem>().Select(item => item.Command));
    }

    [Theory]
    [InlineData("es-ES")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void Sidebar_At820_ShowsEverySectionWithoutScrolling(string language)
    {
        Open(1320, 820, language);
        var sidebar = Assert.Single(Shown<EnhancedSidebar>());
        var scroll = sidebar.FindControl<ScrollViewer>("NavScroll")!;

        Assert.Equal(248, sidebar.Bounds.Width);
        Assert.InRange(scroll.Extent.Height, 1, scroll.Viewport.Height + 0.5);
        var expected = _vm.NavItems.Count + _vm.BottomNavItems.Count + 1;
        Assert.Equal(expected, sidebar.GetVisualDescendants().OfType<Button>()
            .Count(button => button.Classes.Contains("nav-item") && button.Name != "VaultSwitcherTrigger" && button.IsEffectivelyVisible));
        Capture($"barra-1320x820-{language}");

        _vm.ToggleSidebarCommand.Execute(null);
        Spin(300);
        _window.UpdateLayout();
        Assert.Equal(56, sidebar.Bounds.Width);
        // Plegada, el botón sale de la barra y queda al principio de la franja.
        var strip = Assert.Single(Shown<EnhancedTopStrip>());
        var unfold = strip.FindControl<Button>("UnfoldButton")!;
        var fold = sidebar.FindControl<Button>("FoldButton")!;
        Assert.False(fold.IsEffectivelyVisible);
        Assert.True(unfold.IsEffectivelyVisible);
        Assert.InRange(InWindow(unfold).Left - InWindow(sidebar).Right, 0, 16);
        Assert.True(InWindow(unfold).Right <= InWindow(strip.FindControl<Button>("CommandField")!).Left);
        Capture($"barra-plegada-1320x820-{language}");

        // Con el teclado, el foco sigue al botón.
        Assert.True(unfold.Focus(Avalonia.Input.NavigationMethod.Tab));
        _window.KeyPress(Avalonia.Input.Key.Enter, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.Enter, null);
        Spin(300);
        _window.UpdateLayout();
        Assert.Equal(248, sidebar.Bounds.Width);
        Assert.False(unfold.IsEffectivelyVisible);
        Assert.True(fold.IsFocused);
    }

    [Fact]
    public void CommandField_ShowsTheShortcutAndOpensThePaletteUnderIt()
    {
        Open(980, 620);
        var strip = Assert.Single(Shown<EnhancedTopStrip>());
        var field = strip.FindControl<Button>("CommandField")!;
        var actions = _window.FindControl<StackPanel>("TitleActions")!;

        Assert.Equal(ShortcutRegistry.GetGestureDisplay(ShortcutIds.CommandPalette),
            strip.FindControl<TextBlock>("ShortcutText")!.Text);
        // El campo no queda debajo de los avisos ni de los botones de ventana.
        Assert.True(InWindow(field).Right <= InWindow(actions).Left);

        field.Command!.Execute(null);
        Spin(300);
        Assert.True(_vm.CommandPalette.IsOpen);
        Assert.Same(field, _window.FindControl<Popup>("CommandPalettePopup")!.PlacementTarget);
        Capture("paleta-980x620");
    }

    [Fact]
    public void SimplifiedView_KeepsStateModesAndActions()
    {
        Open(980, 620, notesView: "Simple");
        try
        {
            OpenNote("Informe trimestral");
            var bar = Assert.Single(Editor.GetVisualDescendants().OfType<EnhancedEditorBar>());
            // Sin formato, panel ni etiquetas, como en la predeterminada; el guardado sigue explicado.
            Assert.False(bar.FindControl<StackPanel>("FormatRow")!.IsEffectivelyVisible);
            Assert.True(bar.FindControl<Button>("MoreButton")!.IsEffectivelyVisible);
            Assert.True(Editor.GetVisualDescendants().OfType<TextBlock>()
                .Single(t => t.Name == "SaveStatusLabel").IsEffectivelyVisible);
            Assert.DoesNotContain(Editor.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "TagsBox" && border.IsEffectivelyVisible);
            Capture("simplificada-980x620");
        }
        finally
        {
            EditorPreferences.SimplifiedNotesView = false;
        }
    }

    [Fact]
    public void ExternalConflictAndDailyNote_StayInSight()
    {
        Open(980, 620);
        OpenNote("Informe trimestral");
        var note = _vm.Notes!.ActiveEditor!;
        var text = Editor.FindControl<TextEditor>("Editor")!;
        text.Document.Insert(0, "Sin guardar. ");
        File.WriteAllText(note.Note.FullPath, "Desde otro editor.");
        // Lo detecta el vigilante real, que espera antes de avisar. Provocarlo además a mano dejaba su aviso
        // en camino, y al llegar reabría el diálogo ya cerrado.
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (!note.IsExternalConflictOpen && DateTime.UtcNow < deadline) Spin(100);
        Assert.True(note.IsExternalConflictOpen);
        Spin(600);
        Capture("conflicto-dialogo-980x620");
        note.IsExternalConflictOpen = false;
        Spin(300);

        var bar = Assert.Single(Editor.GetVisualDescendants().OfType<EnhancedEditorBar>());
        var badge = bar.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Command == note.ReopenExternalConflictCommand);
        Assert.True(badge.IsEffectivelyVisible);
        Assert.InRange(InWindow(badge).Right, 0, InWindow(bar).Right + 0.5);
        Capture("conflicto-aviso-980x620");

        _vm.Notes.OpenDailyNoteCommand.Execute(null);
        Spin(500);
        Assert.True(Editor.FindControl<TextEditor>("Editor")!.IsEffectivelyVisible);
        var meta = Assert.Single(Editor.GetVisualDescendants().OfType<EnhancedEditorMeta>());
        Assert.Contains(meta.GetVisualDescendants().OfType<Button>(),
            button => button.Command == _vm.Notes.ActiveEditor!.OpenPreviousDayCommand && button.IsEffectivelyVisible);
        Capture("diaria-980x620");
    }

    [Fact]
    public void Tabs_AreContiguous_ShowTheSaveState_AndMarkTheChosenOne()
    {
        Open(1320, 820);
        OpenNote("Bienvenida");
        OpenNote("Informe trimestral");
        Editor.FindControl<TextEditor>("Editor")!.Document.Insert(0, "Sin guardar. ");
        Spin(50);

        var strip = Assert.Single(Shown<EnhancedEditorTabStripView>());
        var tabs = strip.GetVisualDescendants().OfType<Border>()
            .Where(border => border.Classes.Contains("editor-tab")).OrderBy(tab => InWindow(tab).Left).ToList();
        Assert.Equal(2, tabs.Count);
        Assert.Equal(InWindow(tabs[0]).Right, InWindow(tabs[1]).Left, 0.5);
        Assert.Equal(InWindow(strip).Height, tabs[1].Bounds.Height, 0.5);

        // La franja solo lleva línea por abajo, y la elegida ni esa.
        Assert.Equal(new Thickness(0, 0, 1, 1), tabs[0].BorderThickness);
        Assert.Equal(new Thickness(0, 0, 1, 0), tabs[1].BorderThickness);

        // Cerrar y el estado de guardado, a la vista en todas; la marca, solo en la elegida.
        Assert.All(tabs, tab => Assert.Single(tab.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible));
        var kinds = tabs.Select(tab => Assert.Single(tab.GetVisualDescendants().OfType<Material.Icons.Avalonia.MaterialIcon>(),
            icon => icon.Classes.Contains("severity-icon") && icon.IsEffectivelyVisible).Kind).ToList();
        Assert.Equal([Material.Icons.MaterialIconKind.CheckCircleOutline, Material.Icons.MaterialIconKind.CircleMedium], kinds);
        Assert.Equal([false, true], tabs.Select(tab => tab.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab-mark")).IsVisible));

        // Las del panel lateral, con el mismo aspecto y en frase.
        _vm.Notes!.ActiveEditor!.ToggleSidePanelCommand.Execute(null);
        if (!_vm.Notes.ActiveEditor.IsSidePanelVisible) _vm.Notes.ActiveEditor.ToggleSidePanelCommand.Execute(null);
        Spin(300);
        var panelTabs = Shown<RadioButton>().Where(b => b.Classes.Contains("side-panel-tab")).ToList();
        Assert.Equal(["Esquema", "Enlaces", "Estadísticas", "Historial"],
            panelTabs.Select(tab => ((TextBlock)tab.Content!).Text));
        Assert.All(panelTabs, tab => Assert.Equal(tab.IsChecked == true, tab.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab-mark")).IsVisible));
        Capture("pestanas-1320x820");

        tabs[0].GetVisualDescendants().OfType<Button>().Single().Command!.Execute(tabs[0].DataContext);
        Spin(300);
        Assert.Single(_vm.Notes.OpenEditors);
    }

    [Fact]
    public void Tabs_WithManyNotesAndALongTitle_TruncateAndScroll()
    {
        var names = Enumerable.Range(1, 11).Select(index => $"Nota {index:00}")
            .Append("Acta de la reunión de seguimiento " + new string('a', 160)).ToList();
        Open(980, 620, seed: vault =>
        {
            foreach (var name in names) File.WriteAllText(Path.Combine(vault, name + ".md"), "Texto.\n");
        });
        foreach (var name in names) OpenNote(name);

        var strip = Assert.Single(Shown<EnhancedEditorTabStripView>());
        var tabs = strip.GetVisualDescendants().OfType<Border>()
            .Where(border => border.Classes.Contains("editor-tab")).ToList();
        Assert.Equal(names.Count, tabs.Count);
        Assert.All(tabs, tab => Assert.InRange(tab.Bounds.Width, 168, 240));

        // Las que no caben se alcanzan desplazando, y cerrar todas sigue a la vista.
        var scroll = strip.GetVisualDescendants().OfType<ScrollViewer>().First();
        Assert.True(scroll.Extent.Width > scroll.Viewport.Width);
        var closeAll = strip.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Command == _vm.Notes!.CloseAllEditorsCommand);
        Assert.InRange(InWindow(closeAll).Right, 0, InWindow(strip).Right + 0.5);
        scroll.Offset = new Vector(scroll.Extent.Width, 0);
        Spin(300);
        Capture("pestanas-muchas-980x620");
    }

    [Fact]
    public void Keyboard_ReachesTheOverflowAndTheSidebar_WithVisibleFocus()
    {
        Open(980, 620);
        OpenNote("Informe trimestral");
        var bar = Assert.Single(Editor.GetVisualDescendants().OfType<EnhancedEditorBar>());
        var overflow = bar.FindControl<Button>("OverflowButton")!;

        Assert.True(overflow.Focus(NavigationMethod.Tab));
        Capture("foco-barra-980x620");
        Press(Key.Enter);
        var popup = bar.FindControl<Popup>("OverflowPopup")!;
        Assert.True(popup.IsOpen);
        var items = bar.FindControl<WrapPanel>("OverflowPanel")!;
        Control Focused() => Assert.IsAssignableFrom<Control>(_window.FocusManager!.GetFocusedElement());
        var first = Focused();
        Assert.Contains(items, first.GetSelfAndVisualAncestors().OfType<Control>());
        Press(Key.Tab);
        Assert.NotSame(first, Focused());
        Assert.Contains(items, Focused().GetSelfAndVisualAncestors().OfType<Control>());
        Capture("foco-desbordamiento-980x620");
        Press(Key.Escape);
        Assert.False(popup.IsOpen);
        Assert.Same(overflow, Focused());

        var row = Shown<Button>().First(button => button.Classes.Contains("nav-item") && button.Name is null);
        Assert.True(row.Focus(NavigationMethod.Tab));
        Capture("foco-barra-lateral-980x620");
    }

    private void Press(Key key)
    {
        _window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        _window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        Spin(300);
    }

    [Theory]
    [InlineData("Light", "Square", null, 980, 620, "claro-980x620")]
    [InlineData("Dark", "Square", null, 980, 620, "oscuro-980x620")]
    [InlineData("Light", "Square", null, 1320, 820, "claro-1320x820")]
    [InlineData("Dark", "Square", null, 1320, 820, "oscuro-1320x820")]
    [InlineData("Dark", "Rounded", null, 980, 620, "redondeado-980x620")]
    [InlineData("Dark", "Square", "high-contrast-dark", 980, 620, "contraste-oscuro-980x620")]
    [InlineData("Light", "Square", "high-contrast-light", 980, 620, "contraste-claro-980x620")]
    public void Captures(string theme, string corners, string? customTheme, int width, int height, string name)
    {
        // Solo para mirar: sin carpeta de capturas no hay nada que comprobar aquí.
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is null) return;
        Open(width, height, theme: theme, corners: corners, customTheme: customTheme);
        _vm.NavigateCommand.Execute(AppPage.Dashboard);
        Spin(400);
        Capture($"{name}-marco");
        OpenNote("Bienvenida");
        Capture($"{name}-editor");
        _vm.Notes!.ActiveEditor!.ToggleSidePanelCommand.Execute(null);
        Spin(300);
        Capture($"{name}-editor-panel");
        _vm.Notes.ActiveEditor.ToggleSidePanelCommand.Execute(null);
        _vm.Notes.ActiveEditor.ToggleZenModeCommand.Execute(null);
        Spin(300);
        Capture($"{name}-zen");
        _vm.Notes.ActiveEditor.ToggleZenModeCommand.Execute(null);
        Spin(200);
    }

    private void Capture(string name)
    {
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is not { Length: > 0 } output) return;
        if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is null) return;
        Directory.CreateDirectory(output);
        Spin(250);
        _window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var frame = _window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(output, $"{name}.png"), PngBitmapEncoderOptions.Default);
    }
}
