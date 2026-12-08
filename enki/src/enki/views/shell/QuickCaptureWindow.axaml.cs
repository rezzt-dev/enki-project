using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using enki.Services;
using enki.ViewModels;

namespace enki;

public partial class QuickCaptureWindow : Window
{
    private QuickCaptureViewModel? _subscribedViewModel;

    public QuickCaptureWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => SubscribeToViewModel();
        Activated += (_, _) => Dispatcher.UIThread.Post(FocusEditor, DispatcherPriority.Input);
        Closed += (_, _) =>
        {
            ShapeService.Changed -= ApplyShape;
            UnsubscribeFromViewModel();
        };
        ShapeService.Changed += ApplyShape;
        ApplyShape();
    }

    /// <summary>La ventana no tiene marco del sistema: con esquinas redondeadas (<c>RadiusSurfaceL</c>) hay
    /// que dejar transparente lo que queda fuera del recuadro, o las esquinas del propio lienzo de la
    /// ventana asomarían por detrás. En el modo Cuadrado conserva el fondo opaco de siempre; el recuadro
    /// pinta el mismo color, así que no hay diferencia visible.</summary>
    private void ApplyShape()
    {
        var rounded = ShapeService.Current == CornerStyle.Rounded;
        TransparencyLevelHint = rounded
            ? [WindowTransparencyLevel.Transparent]
            : [WindowTransparencyLevel.None];
        if (rounded) Background = Avalonia.Media.Brushes.Transparent;
        else this.Bind(BackgroundProperty, this.GetResourceObservable("AppBackgroundBrush"));
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private void SubscribeToViewModel()
    {
        UnsubscribeFromViewModel();
        if (DataContext is not QuickCaptureViewModel viewModel) return;
        _subscribedViewModel = viewModel;
        viewModel.CloseRequested += CloseFromViewModel;
        Width = 560 * viewModel.UiZoomScale;
        Height = 430 * viewModel.UiZoomScale;
    }

    private void UnsubscribeFromViewModel()
    {
        if (_subscribedViewModel is not null) _subscribedViewModel.CloseRequested -= CloseFromViewModel;
        _subscribedViewModel = null;
    }

    private void CloseFromViewModel() => Close();

    private void FocusEditor()
    {
        var editor = this.FindControl<TextBox>("CaptureTextBox");
        editor?.Focus();
        editor?.CaretIndex = editor.Text?.Length ?? 0;
    }

    private void Header_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
    }
}
