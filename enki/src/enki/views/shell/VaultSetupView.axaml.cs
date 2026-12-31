using Avalonia.Controls;
using Avalonia.Input;

namespace enki.Views;

public partial class VaultSetupView : UserControl
{
    private readonly object? _defaultContent;

    public VaultSetupView()
    {
        InitializeComponent();
        _defaultContent = Content;
        ApplyDesign();
    }

    /// <summary>Pone la composición del diseño activo (ver <see cref="DesignViews"/>). La llama también la
    /// ventana al cambiar de diseño, porque estas pantallas viven tanto como ella.</summary>
    public void ApplyDesign()
    {
        var content = DesignViews.CreateEnhanced(typeof(VaultSetupView)) ?? _defaultContent;
        if (!ReferenceEquals(Content, content)) Content = content;
    }

    /// <summary>This screen has no brand header to drag from (unlike the shell's sidebar — see
    /// MainWindow's TitleBar_PointerPressed), so its own background stands in while the custom title
    /// bar setting is on. Only starts the drag when the press lands on the background itself, not when
    /// it bubbles up from one of the "crear/abrir vault" buttons.</summary>
    private void Background_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, sender)) return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

        (TopLevel.GetTopLevel(this) as Window)?.BeginMoveDrag(e);
    }
}
