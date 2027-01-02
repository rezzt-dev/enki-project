using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using enki.Views;
using Xunit;

namespace enki.UITests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class EditorContentToolsUiTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "enki-content-ui-" + Guid.NewGuid().ToString("N"));
    private readonly VaultService _vault;
    private readonly EditorViewModel _vm;
    private readonly EditorView _view;
    private readonly TextEditor _editor;
    private readonly Window _window;

    public EditorContentToolsUiTests()
    {
        HeadlessApp.EnsureInitialized();
        _vault = new VaultService(new SettingsService(_directory));
        _vault.InitializeVault(Path.Combine(_directory, "vault"), seedWelcomeNote: false);
        _vm = NewEditor("Documento", "Texto de prueba");
        _view = new EditorView { DataContext = _vm };
        _window = new Window { Content = _view, Width = 1200, Height = 800 };
        _window.Show();
        _window.UpdateLayout();
        _editor = _view.FindControl<TextEditor>("Editor")!;
    }

    private EditorViewModel NewEditor(string title, string content) => new(_vault,
        _vault.CreateNote(title, initialContent: content), () => { }, () => { });

    private Control Open(string name)
    {
        HeadlessApp.PostToDispatcher();
        var owner = _view.FindControl<Button>(name)!;
        owner.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Pump();
        var popup = _view.FindControl<Popup>(name.Replace("Button", "Popup", StringComparison.Ordinal))!;
        Assert.True(popup.IsOpen);
        return popup.Child!;
    }

    private void Pump()
    {
        Dispatcher.UIThread.RunJobs();
        _window.UpdateLayout();
    }

    private static void Execute(Control content, ContentToolAction action)
    {
        var button = content.GetVisualDescendants().OfType<Button>()
            .Single(b => b.CommandParameter is ContentToolAction candidate && candidate == action);
        Assert.NotNull(button.Command);
        Assert.True(button.IsEffectivelyEnabled);
        button.Command!.Execute(button.CommandParameter);
    }

    [Fact]
    public void TableDesigner_BindsDimensionsAndInsertsThroughItsRealButton()
    {
        _editor.CaretOffset = _editor.Document.TextLength;
        var popup = Open("TableToolsButton");
        var inputs = popup.GetVisualDescendants().OfType<NumericUpDown>().ToArray();
        Assert.Equal(2, inputs.Length);
        inputs[0].Value = 3;
        inputs[1].Value = 4;
        Assert.Equal(3, _vm.ContentTools.TableRows);
        Assert.Equal(4, _vm.ContentTools.TableColumns);
        Capture("table-tools");
        Execute(popup, ContentToolAction.InsertTable);
        var table = enki.Views.Editor.Markdown.MarkdownTableEditing.At(_editor.Document, _editor.CaretOffset)!.Value.Table;
        Assert.Equal(3, table.BodyRowCount);
        Assert.Equal(4, table.ColumnCount);
        Assert.True(_vm.IsDirty);
        _vm.SaveNowCommand.Execute(null);
        Assert.Equal(_editor.Text, File.ReadAllText(_vm.Note.FullPath));
        _editor.Undo();
        Assert.Equal("Texto de prueba", _editor.Text);
    }

    [Fact]
    public void TableContext_UsesTheCurrentCellAndPreservesUndo()
    {
        const string table = "| a | b |\n| --- | ---: |\n| uno | dos |";
        _editor.Text = table;
        _editor.CaretOffset = table.IndexOf("dos", StringComparison.Ordinal);
        var popup = Open("TableToolsButton");
        Assert.True(_vm.ContentTools.HasTable);
        Capture("table-context");
        Execute(popup, ContentToolAction.TableColumnLeft);
        Assert.Equal(3, enki.Views.Editor.Markdown.MarkdownTableEditing.At(_editor.Document, _editor.CaretOffset)!.Value.Table.ColumnCount);
        Assert.Contains("| uno |  | dos |", _editor.Text);
        _editor.Undo();
        Assert.Equal(table, _editor.Text);
        _editor.CaretOffset = 2;
        popup = Open("TableToolsButton");
        var delete = popup.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.CommandParameter, ContentToolAction.TableDeleteRow));
        Assert.False(delete.IsEffectivelyEnabled);
    }

    [Fact]
    public void ImageInspector_BindsAltAndSizeWithoutChangingTheDestination()
    {
        const string original = "![Descripción](foto%20ñ.png \"Título\")";
        using var bitmap = new SkiaSharp.SKBitmap(640, 360);
        using (var canvas = new SkiaSharp.SKCanvas(bitmap))
        {
            canvas.Clear(SkiaSharp.SKColors.LightGray);
            using var paint = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.DimGray };
            canvas.DrawRect(80, 60, 480, 240, paint);
        }
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        var imageBytes = encoded.ToArray();
        var imagePath = Path.Combine(_vault.VaultPath, "foto ñ.png");
        File.WriteAllBytes(imagePath, imageBytes);
        _editor.Text = original;
        _editor.CaretOffset = 5;
        var popup = Open("ImageToolsButton");
        Assert.True(_vm.ContentTools.HasImage);
        popup.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "ImageAltInput").Text = "Árbol en España";
        var dimensions = popup.GetVisualDescendants().OfType<NumericUpDown>().ToArray();
        dimensions[0].Value = 320;
        dimensions[1].Value = 180;
        Capture("image-properties");
        Execute(popup, ContentToolAction.ApplyImage);
        Assert.Equal("![Árbol en España|320x180](foto%20ñ.png \"Título\")", _editor.Text);
        Assert.Equal(imageBytes, File.ReadAllBytes(imagePath));
        _editor.CaretOffset = _editor.Document.TextLength;
        Capture("image-resized");
        _editor.Undo();
        Assert.Equal(original, _editor.Text);
    }

    [Fact]
    public void ImageInspector_RejectsAnExternalReloadWhileTheFormIsOpen()
    {
        HeadlessApp.PostToDispatcher();
        _editor.Text = "![antigua](a.png)";
        _vm.SaveNowCommand.Execute(null);
        _editor.CaretOffset = 5;
        Open("ImageToolsButton");
        _vm.ContentTools.ImageWidth = 640;
        File.WriteAllText(_vm.Note.FullPath, "![nueva](b.png)");
        _vm.HandleExternalChange(new(_vm.Note.FullPath, VaultExternalChangeKind.Modified));
        _vm.ContentTools.ExecuteCommand.Execute(ContentToolAction.ApplyImage);
        Assert.True(_vm.ContentTools.HasStatus);
        Assert.Equal("![nueva](b.png)", _editor.Text);
        Assert.Equal("![nueva](b.png)", File.ReadAllText(_vm.Note.FullPath));
    }

    [Fact]
    public void Tools_DoNotEditReadingModeOrAnotherTabsDocument()
    {
        var original = _editor.Text;
        _vm.ToggleReadingModeCommand.Execute(null);
        _vm.ContentTools.ExecuteCommand.Execute(ContentToolAction.Upper);
        Assert.Equal(original, _editor.Text);
        _vm.ToggleReadingModeCommand.Execute(null);
        var other = NewEditor("Otra", "otro texto");
        _view.DataContext = other;
        _vm.ContentTools.ExecuteCommand.Execute(ContentToolAction.Upper);
        Assert.Equal("otro texto", _editor.Text);
        Assert.True(other.Close());
    }

    [Fact]
    public void TextTools_FormatSelectionAndUndoInOneStep()
    {
        _editor.Select(0, 5);
        ExecuteTextMenu(ContentToolAction.Underline);
        Assert.Equal("<u>Texto</u> de prueba", _editor.Text);
        _editor.Undo();
        Assert.Equal("Texto de prueba", _editor.Text);
        _editor.Select(0, 5);
        ExecuteTextMenu(ContentToolAction.Upper);
        Assert.Equal("TEXTO de prueba", _editor.Text);
    }

    [Theory]
    [InlineData("TableToolsButton", "TableToolsPopup")]
    [InlineData("ImageToolsButton", "ImageToolsPopup")]
    public void Popovers_UseTheSharedOverlayAndEscapeRestoresFocus(string buttonName, string popupName)
    {
        var child = Open(buttonName);
        var popup = _view.FindControl<Popup>(popupName)!;
        Assert.True(popup.ShouldUseOverlayLayer);
        Assert.Same(_window, TopLevel.GetTopLevel(child));
        child.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = child });
        Assert.False(popup.IsOpen);
        Assert.True(_view.FindControl<Button>(buttonName)!.IsFocused);
    }

    private void ExecuteTextMenu(ContentToolAction action)
    {
        var owner = _view.FindControl<Button>("TextToolsButton")!;
        owner.Flyout!.ShowAt(owner);
        Pump();
        var item = ((MenuFlyout)owner.Flyout).Items.OfType<MenuItem>().Single(i => Equals(i.CommandParameter, action));
        Assert.NotNull(item.Command);
        item.Command!.Execute(item.CommandParameter);
    }

    private void Capture(string name)
    {
        var directory = Environment.GetEnvironmentVariable("ENKI_CONTENT_SCREENSHOTS");
        if (string.IsNullOrEmpty(directory)) return;
        var until = DateTime.UtcNow.AddMilliseconds(200);
        while (DateTime.UtcNow < until)
        {
            Pump();
            System.Threading.Thread.Sleep(10);
        }
        Directory.CreateDirectory(directory);
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)_window.Bounds.Width, (int)_window.Bounds.Height));
        bitmap.Render(_window);
        bitmap.Save(Path.Combine(directory, name + ".png"), PngBitmapEncoderOptions.Default);
    }

    public void Dispose()
    {
        _vm.Close();
        _window.Close();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }
}
