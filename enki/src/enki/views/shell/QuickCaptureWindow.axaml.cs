using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using enki.Services;
using enki.ViewModels;
using enki.Views;

namespace enki;

public partial class QuickCaptureWindow : Window
{
    private QuickCaptureViewModel? _subscribedViewModel;
    private readonly object? _defaultContent;

    public QuickCaptureWindow()
    {
        InitializeComponent();
        _defaultContent = Content;
        ApplyDesign();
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

    /// <summary>Pone el contenido del diseño activo (ver <see cref="DesignViews"/>). El borrador y el destino
    /// viven en el ViewModel, así que cambiar de diseño con la ventana abierta no los toca.</summary>
    public void ApplyDesign()
    {
        var content = DesignViews.CreateEnhanced(typeof(QuickCaptureWindow)) ?? _defaultContent;
        if (!ReferenceEquals(Content, content)) Content = content;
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
        if (Content is EnhancedCaptureWindowView enhanced)
        {
            enhanced.FocusEditor();
            return;
        }

        var editor = this.FindControl<TextBox>("CaptureTextBox");
        editor?.Focus();
        editor?.CaretIndex = editor.Text?.Length ?? 0;
    }

    private void Header_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
    }
}
