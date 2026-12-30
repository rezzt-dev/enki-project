using System;
using Avalonia;
using enki.Services;
using Xunit;

namespace enki.UITests;

/// <summary>La interfaz mejorada carga sus estilos en caliente y los retira al volver a la predeterminada.</summary>
[Collection(AvaloniaHeadlessCollection.Name)]
public class InterfaceDesignUiTests : IDisposable
{
    public InterfaceDesignUiTests()
    {
        HeadlessApp.EnsureInitialized();
        InterfaceDesignService.Apply(InterfaceDesign.Default);
    }

    public void Dispose() => InterfaceDesignService.Apply(InterfaceDesign.Default);

    [Fact]
    public void Switching_AddsAndRemovesTheEnhancedStylesOnce()
    {
        var styles = Application.Current!.Styles;
        var original = styles.Count;
        var changes = 0;
        void OnChanged() => changes++;
        InterfaceDesignService.Changed += OnChanged;
        try
        {
            InterfaceDesignService.Apply(InterfaceDesign.Enhanced);
            InterfaceDesignService.Apply(InterfaceDesign.Enhanced);
            Assert.Equal(original + 1, styles.Count);
            // Obliga a cargar el XAML: un StyleInclude roto solo falla al leer su contenido.
            Assert.NotNull(((Avalonia.Markup.Xaml.Styling.StyleInclude)styles[original]).Loaded);

            InterfaceDesignService.Apply(InterfaceDesign.Default);
            Assert.Equal(original, styles.Count);
            Assert.Equal(2, changes);
        }
        finally { InterfaceDesignService.Changed -= OnChanged; }
    }
}
