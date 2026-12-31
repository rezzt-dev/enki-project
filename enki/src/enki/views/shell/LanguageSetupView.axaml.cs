using Avalonia.Controls;
using Avalonia.Input;

namespace enki.Views;

public partial class LanguageSetupView : UserControl
{
    private readonly object? _defaultContent;

    public LanguageSetupView()
    {
        InitializeComponent();
        _defaultContent = Content;
        ApplyDesign();
    }

    /// <summary>Pone la composición del diseño activo (ver <see cref="DesignViews"/>). La llama también la
    /// ventana al cambiar de diseño, porque estas pantallas viven tanto como ella.</summary>
    public void ApplyDesign()
    {
        var content = DesignViews.CreateEnhanced(typeof(LanguageSetupView)) ?? _defaultContent;
        if (!ReferenceEquals(Content, content)) Content = content;
    }

    /// <summary>Igual que <see cref="VaultSetupView"/>: esta pantalla no tiene sidebar ni cabecera de
    /// marca para arrastrar, así que su fondo sirve como superficie de arrastre mientras la barra de
    /// título personalizada esté activa.</summary>
    private void Background_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, sender)) return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

        (TopLevel.GetTopLevel(this) as Window)?.BeginMoveDrag(e);
    }
}
