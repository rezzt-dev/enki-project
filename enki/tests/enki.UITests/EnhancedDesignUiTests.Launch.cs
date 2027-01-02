using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using enki.Services;
using enki.Views;
using Xunit;
using static enki.UITests.UiAuditCaptureTests;

namespace enki.UITests;

/// <summary>Arranque, primer uso y captura rápida de la mejorada.</summary>
public sealed partial class EnhancedDesignUiTests
{
    [Theory]
    [InlineData("", "Dark", 980, 620)]
    [InlineData("es-ES", "Light", 980, 620)]
    [InlineData("de-DE", "Dark", 980, 620)]
    [InlineData("fr-FR", "Light", 1320, 820)]
    public void FirstRun_ShowsItsEnhancedScreenWholeAndReachableByKeyboard(string language, string theme, int width, int height)
    {
        // Sin idioma se elige idioma; con idioma y sin almacén, el almacén.
        enki.Localization.LocalizationService.Instance.SetLanguage(language.Length == 0 ? "es-ES" : language);
        var settings = new SettingsService(_directory);
        settings.Settings.Language = language;
        settings.Settings.Theme = theme;
        settings.Settings.InterfaceDesign = nameof(InterfaceDesign.Enhanced);
        settings.Save();
        Application.Current!.RequestedThemeVariant = theme == "Light"
            ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
        InterfaceDesignService.Apply(InterfaceDesign.Enhanced);
        HeadlessApp.PostToDispatcher();
        _window = new MainWindow(settings) { Width = width, Height = height };
        _window.Show();
        Spin(300);
        var overlay = _window.FindControl<StartupScreen>("StartupOverlay")!;
        var deadline = DateTime.UtcNow.AddSeconds(8);
        while ((overlay.IsVisible || _window.DataContext is null) && DateTime.UtcNow < deadline) Spin(100);
        Spin(300);
        _window.UpdateLayout();

        Control screen = language.Length == 0
            ? Assert.Single(Shown<EnhancedLanguageSetupView>())
            : Assert.Single(Shown<EnhancedVaultSetupView>());
        var buttons = screen.GetVisualDescendants().OfType<Button>()
            .Where(button => button.IsEffectivelyVisible && button.TemplatedParent is null).ToList();
        Assert.NotEmpty(buttons);
        Assert.All(buttons, button =>
        {
            Assert.InRange(InWindow(button).Right, 0, _window.Bounds.Width);
            Assert.True(button.Focusable);
        });
        Assert.True(buttons[0].Focus(NavigationMethod.Tab));
        Capture($"primer-uso-{(language.Length == 0 ? "idioma" : "almacen-" + language)}-{theme}-{width}x{height}".ToLowerInvariant());
    }

    private QuickCaptureWindow CaptureWindow() => (QuickCaptureWindow)typeof(MainWindow)
        .GetField("_quickCaptureWindow", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_window)!;

    private static void CaptureOf(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("ENKI_UI_AUDIT") is not { Length: > 0 } output) return;
        if (Environment.GetEnvironmentVariable("ENKI_GRAPH_PREVIEW") is null) return;
        Directory.CreateDirectory(output);
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var frame = window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(output, $"{name}.png"), PngBitmapEncoderOptions.Default);
    }

    [Theory]
    [InlineData("es-ES")]
    [InlineData("de-DE")]
    public void QuickCapture_IsWrittenAndSavedWithoutTheMouse(string language)
    {
        Open(980, 620, language);
        _window.ShowQuickCapture();
        Spin(600);
        var window = CaptureWindow();
        var view = Assert.IsType<EnhancedCaptureWindowView>(window.Content);
        var editor = Assert.IsType<TextBox>(window.FocusManager!.GetFocusedElement());
        Assert.Equal("CaptureTextBox", editor.Name);

        window.KeyTextInput("Idea sin ratón mañana a las 10 #trabajo");
        Spin(400);
        CaptureOf(window, $"captura-ventana-{language}".ToLowerInvariant());
        Assert.All(view.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible),
            button => Assert.InRange(button.TranslatePoint(new Point(button.Bounds.Width, button.Bounds.Height), window)!.Value.Y, 0, window.Bounds.Height));

        window.KeyPress(Key.Enter, RawInputModifiers.Control, PhysicalKey.Enter, null);
        Spin(800);
        Assert.False(window.IsVisible);
        Assert.Equal(string.Empty, _vm.QuickCapture.Draft);
        Assert.Contains(Directory.EnumerateFiles(Path.Combine(_directory, "vault"), "*.md", SearchOption.AllDirectories),
            file => File.ReadAllText(file).Contains("Idea sin ratón"));
    }

    [Fact]
    public void QuickCapture_OpenWhileTheDesignChanges_TakesTheOtherLookAndKeepsTheDraft()
    {
        Open(980, 620);
        _window.ShowQuickCapture();
        Spin(500);
        var window = CaptureWindow();
        _vm.QuickCapture.Draft = "Borrador a medias";

        InterfaceDesignService.Apply(InterfaceDesign.Default);
        Spin(800);
        Assert.IsNotType<EnhancedCaptureWindowView>(window.Content);
        InterfaceDesignService.Apply(InterfaceDesign.Enhanced);
        Spin(800);
        Assert.IsType<EnhancedCaptureWindowView>(window.Content);
        Assert.Equal("Borrador a medias", _vm.QuickCapture.Draft);
        window.Close();
    }

    [Fact]
    public void TitleBarCaptureAndWebClip_OpenWithTheKeyboardInTheirFieldAndCloseWithEsc()
    {
        Open(980, 620);
        _vm.QuickCapture.ToggleCommand.Execute(null);
        Spin(600);
        var popup = Shown<EnhancedTitleBarView>().Single().FindControl<Popup>("InboxPopup")!;
        var capture = Panel<EnhancedCapturePopup>(popup);
        Assert.True(popup.IsOpen);
        var root = TopLevel.GetTopLevel(capture)!;
        Assert.Equal("CaptureTextBox", Assert.IsType<TextBox>(root.FocusManager!.GetFocusedElement()).Name);
        _vm.QuickCapture.Draft = "Comprar tinta el viernes";
        Spin(300);
        Capture("captura-franja-980x620");
        root.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Spin(300);
        Assert.False(_vm.QuickCapture.IsOpen);

        _vm.WebClip.ShowCommand.Execute(null);
        Spin(600);
        var clip = Shown<EnhancedTitleBarView>().Single().FindControl<Popup>("WebClipPopup")!;
        var panel = Panel<EnhancedWebClipPanel>(clip);
        root = TopLevel.GetTopLevel(panel)!;
        Assert.Equal("UrlBox", Assert.IsType<TextBox>(root.FocusManager!.GetFocusedElement()).Name);
        Capture("pagina-web-980x620");
        root.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Spin(300);
        Assert.False(_vm.WebClip.IsOpen);
    }

    [Fact]
    public void Startup_UsesTheQuietBrand()
    {
        Open(980, 620);
        var overlay = _window.FindControl<StartupScreen>("StartupOverlay")!;
        overlay.IsVisible = true;
        overlay.Opacity = 1;
        Spin(100);
        _window.UpdateLayout();
        var texts = overlay.GetVisualDescendants().OfType<TextBlock>().ToList();
        Assert.Equal(2, texts.Single(text => text.Classes.Contains("brand-mark")).LetterSpacing);
        Assert.Equal(0, texts.Single(text => text.Classes.Contains("brand-tagline")).LetterSpacing);
        Capture("arranque-980x620");
    }
}
