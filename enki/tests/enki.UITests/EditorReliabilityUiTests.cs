using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using System.Linq;
using Avalonia.Input;
using Avalonia.Threading;
using AvaloniaEdit;
using enki.Services;
using enki.Models;
using enki.ViewModels;
using enki.Views;
using Xunit;

namespace enki.UITests;

[Collection(AvaloniaHeadlessCollection.Name)]
public sealed class EditorReliabilityUiTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "enki-editor-" + Guid.NewGuid().ToString("N"));
    private readonly Window _window;
    private readonly EditorView _view;
    private readonly VaultService _vault;
    private readonly TextEditor _text;
    private readonly EditorViewModel _vm;

    public EditorReliabilityUiTests()
    {
        HeadlessApp.EnsureInitialized();
        var settings = new SettingsService(_directory);
        _vault = new VaultService(settings);
        _vault.InitializeVault(Path.Combine(_directory, "vault"), seedWelcomeNote: false);
        _vm = NewEditor("Uno", "uno dos uno");
        _view = new EditorView { DataContext = _vm };
        _window = new Window { Content = _view, Width = 1100, Height = 750 };
        _window.Show();
        _window.UpdateLayout();
        _text = _view.FindControl<TextEditor>("Editor")!;
    }

    private EditorViewModel NewEditor(string title, string content) =>
        new(_vault, _vault.CreateNote(title, initialContent: content), () => { }, () => { });

    [Fact]
    public void ReplaceAll_IsOneUndoAndKeepsEarlierEdits()
    {
        _text.Document.UndoStack.ClearAll();
        _text.Document.Insert(_text.Document.TextLength, " fin");
        _vm.FindReplace.SearchText = "uno";
        _vm.FindReplace.ReplaceText = "tres";
        _vm.FindReplace.ReplaceAllCommand.Execute(null);
        Assert.Equal("tres dos tres fin", _text.Text);
        _text.Undo();
        Assert.Equal("uno dos uno fin", _text.Text);
        Assert.True(_text.CanUndo);
        _text.Undo();
        Assert.Equal("uno dos uno", _text.Text);
    }

    [Fact]
    public void RegexOptions_ReachSelectionReplacementAndStatus()
    {
        _vm.FindReplace.SearchText = "(u)no";
        _vm.FindReplace.UseRegex = true;
        _vm.FindReplace.ReplaceText = "$1na";
        _vm.FindReplace.FindNextCommand.Execute(null);
        Assert.Equal("uno", _text.SelectedText);
        Assert.Equal(2, _vm.FindReplace.TotalMatches);
        _vm.FindReplace.ReplaceAllCommand.Execute(null);
        Assert.Equal("una dos una", _text.Text);
        _vm.FindReplace.SearchText = "[";
        _vm.FindReplace.ReplaceAllCommand.Execute(null);
        Assert.True(_vm.FindReplace.HasError);
        Assert.Equal("una dos una", _text.Text);
    }

    [Fact]
    public void ReadingMode_PreventsTypingFormattingAndReplacement_WithoutChangingSelection()
    {
        _text.Select(0, 3);
        _vm.ToggleReadingModeCommand.Execute(null);
        Assert.True(_text.IsReadOnly);
        _text.TextArea.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "(", Source = _text.TextArea });
        _text.TextArea.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.B, KeyModifiers = KeyModifiers.Control, Source = _text.TextArea });
        _vm.FindReplace.SearchText = "uno";
        _vm.FindReplace.ReplaceText = "otro";
        _vm.FindReplace.ReplaceAllCommand.Execute(null);
        Assert.Equal("uno dos uno", _text.Text);
        Assert.Equal("uno", _text.SelectedText);
        _vm.ToggleSourceModeCommand.Execute(null);
        _vm.ToggleReadingModeCommand.Execute(null);
        Assert.False(_text.IsReadOnly);
        Assert.False(_vm.IsDirty);
    }

    [Fact]
    public void SwitchingAndDetaching_DoNotLeaveOldSearchHandlers_AndRestoreSelection()
    {
        _text.Select(4, 3);
        var second = NewEditor("Dos", "segundo");
        _view.DataContext = second;
        _vm.FindReplace.SearchText = "segundo";
        _vm.FindReplace.ReplaceText = "ERROR";
        _vm.FindReplace.ReplaceAllCommand.Execute(null);
        Assert.Equal("segundo", _text.Text);
        _view.DataContext = _vm;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("dos", _text.SelectedText);
        _window.Content = null;
        _vm.FindReplace.SearchText = "uno";
        _vm.FindReplace.ReplaceAllCommand.Execute(null);
        Assert.Equal("uno dos uno", _vm.Document.Text);
        _window.Content = _view;
        Dispatcher.UIThread.RunJobs();
        _vm.FindReplace.ReplaceText = "otra";
        _vm.FindReplace.ReplaceAllCommand.Execute(null);
        Assert.Equal("otra dos otra", _text.Text);
        Assert.True(second.Close());
    }

    [Fact]
    public void SaveFailure_IsVisibleDeduplicatedAndCloseKeepsTheTabOpen()
    {
        _text.Document.Insert(_text.Document.TextLength, " pendiente");
        var vaultPath = _vault.VaultPath;
        Directory.Move(vaultPath, vaultPath + "-offline");
        _vm.SaveNowCommand.Execute(null);
        Assert.True(_vm.HasSaveError);
        Assert.False(_vm.ShowSavedIcon);
        Assert.False(_vm.Close());
        Assert.True(_vm.IsDirty);
        Directory.Move(vaultPath + "-offline", vaultPath);
        _vm.SaveNowCommand.Execute(null);
        Assert.False(_vm.HasSaveError);
        Assert.True(_vm.ShowSavedIcon);
        Assert.Equal(_text.Text, File.ReadAllText(_vm.Note.FullPath));
    }

    [Fact]
    public void ConflictCopy_PreservesBothVersionsAndClosedTabIgnoresQueuedEvents()
    {
        _text.Document.Insert(_text.Document.TextLength, " local");
        File.WriteAllText(_vm.Note.FullPath, "externa");
        _vm.HandleExternalChange(new(_vm.Note.FullPath, VaultExternalChangeKind.Modified));
        _vm.SaveMineAsCopyCommand.Execute(null);
        Assert.Equal("externa", _text.Text);
        Assert.Contains(_vault.GetNotes(), n => n.FullPath != _vm.Note.FullPath && _vault.ReadContent(n) == "uno dos uno local");
        Assert.True(_vm.Close());
        File.WriteAllText(_vm.Note.FullPath, "después");
        _vm.HandleExternalChange(new(_vm.Note.FullPath, VaultExternalChangeKind.Modified));
        Assert.Equal("externa", _vm.Document.Text);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void HeadingToolbar_FormatsAndUndoesHigherLevels(int level)
    {
        _text.CaretOffset = 0;
        var button = _view.GetVisualDescendants().OfType<Button>().Single(b =>
            b.Content is Material.Icons.Avalonia.MaterialIcon icon && icon.Kind == Enum.Parse<Material.Icons.MaterialIconKind>($"FormatHeader{level}"));
        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(new string('#', level) + " uno dos uno", _text.Text);
        _text.Undo();
        Assert.Equal("uno dos uno", _text.Text);
    }

    [Theory]
    [InlineData(false, 1100, 14.5)]
    [InlineData(true, 760, 19.0)]
    public void ModesAndSearch_AreUsableAtNarrowWidthsAndLargerFonts(bool light, int width, double size)
    {
        var theme = Application.Current!.RequestedThemeVariant;
        var fontSize = EditorPreferences.FontSize;
        var captureVm = NewEditor("Nota de prueba", "# Nota de prueba\n\nTexto **destacado** y _cursiva_.\n\n- [ ] Tarea pendiente\n- Segundo elemento\n\n| Campo | Valor |\n| --- | ---: |\n| Año | 2026 |\n\n```csharp\nvar dato = 42;\n```\n");
        _view.DataContext = captureVm;
        try
        {
            Application.Current.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
            EditorPreferences.FontSize = size;
            _window.Width = width;
            captureVm.FindReplace.IsOpen = true;
            captureVm.FindReplace.SearchText = "Texto";
            captureVm.FindReplace.RefreshStatus();
            var until = DateTime.UtcNow + EditorDebounce.Delay + TimeSpan.FromMilliseconds(150);
            while (DateTime.UtcNow < until)
            {
                Dispatcher.UIThread.RunJobs();
                _window.UpdateLayout();
                System.Threading.Thread.Sleep(10);
            }
            Assert.True(captureVm.Outline.HasItems);
            Assert.True(_text.Bounds.Width > 100);
            foreach (var command in new[] { captureVm.SaveNowCommand, captureVm.ToggleSourceModeCommand, captureVm.ToggleReadingModeCommand })
            {
                var button = _view.GetVisualDescendants().OfType<Button>().Single(b => ReferenceEquals(b.Command, command));
                Assert.True(button.IsEffectivelyVisible);
                var point = button.TranslatePoint(default, _view)!.Value;
                Assert.InRange(point.X + button.Bounds.Width, 0, _view.Bounds.Width + 1);
            }
            var capture = Environment.GetEnvironmentVariable("ENKI_EDITOR_SCREENSHOTS");
            if (!string.IsNullOrEmpty(capture))
            {
                Directory.CreateDirectory(capture);
                using var bitmap = new RenderTargetBitmap(new PixelSize((int)_view.Bounds.Width, (int)_view.Bounds.Height));
                bitmap.Render(_view);
                bitmap.Save(Path.Combine(capture, light ? "editor-light.png" : "editor-dark.png"), new PngBitmapEncoderOptions());
            }
        }
        finally
        {
            _view.DataContext = _vm;
            captureVm.Close();
            EditorPreferences.FontSize = fontSize;
            Application.Current.RequestedThemeVariant = theme;
        }
    }

    public void Dispose()
    {
        _vm.Close();
        _window.Close();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }
}
