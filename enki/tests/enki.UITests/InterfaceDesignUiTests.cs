using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using enki.Converters;
using enki.Localization;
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

    [Fact]
    public void Tokens_AreMergedOnceAndRemovedOnTheWayBack()
    {
        var dictionaries = Application.Current!.Resources.MergedDictionaries;
        var original = dictionaries.Count;

        InterfaceDesignService.Apply(InterfaceDesign.Enhanced);
        InterfaceDesignService.Apply(InterfaceDesign.Enhanced);
        Assert.Equal(original + 1, dictionaries.Count);
        Assert.NotNull(((ResourceInclude)dictionaries[original]).Loaded);

        InterfaceDesignService.Apply(InterfaceDesign.Default);
        Assert.Equal(original, dictionaries.Count);
    }

    [Fact]
    public void Tokens_OverrideTheBaseColors_ButNotTheCustomThemeOnes()
    {
        var app = Application.Current!;
        const string key = "AppBackgroundColor";
        Color Resolve()
        {
            Assert.True(app.TryFindResource(key, ThemeVariant.Dark, out var value));
            return (Color)value!;
        }

        var basic = Resolve();
        InterfaceDesignService.Apply(InterfaceDesign.Enhanced);
        var tokens = (ResourceDictionary)((ResourceInclude)app.Resources.MergedDictionaries[^1]).Loaded;
        try
        {
            tokens[key] = Colors.Teal;
            Assert.Equal(Colors.Teal, Resolve());

            // Así escriben los temas personalizados (ThemeRegistry): directamente en Application.Resources.
            app.Resources[key] = Colors.Purple;
            Assert.Equal(Colors.Purple, Resolve());
        }
        finally
        {
            app.Resources.Remove(key);
            tokens.Remove(key);
        }

        InterfaceDesignService.Apply(InterfaceDesign.Default);
        Assert.Equal(basic, Resolve());
    }

    [Fact]
    public void UpperCase_AppliesOnlyToTheDefaultDesign_ExceptOnMicroLabels()
    {
        static object? Convert(IValueConverter converter, string text) =>
            converter.Convert(text, typeof(string), null, new CultureInfo("es-ES"));

        Assert.Equal("AÑADIR NOTA", Convert(UpperCaseConverter.Instance, "Añadir nota"));
        Assert.Equal("MAIN   •   TAREAS", Convert(UpperCaseSpacedBulletConverter.Instance, "Main • Tareas"));
        Assert.Equal("AÑO", Convert(MicroLabelConverter.Instance, "Año"));

        InterfaceDesignService.Apply(InterfaceDesign.Enhanced);

        Assert.Equal("Añadir nota", Convert(UpperCaseConverter.Instance, "Añadir nota"));
        Assert.Equal("Main   •   Tareas", Convert(UpperCaseSpacedBulletConverter.Instance, "Main • Tareas"));
        Assert.Equal("AÑO", Convert(MicroLabelConverter.Instance, "Año"));
    }

    [Fact]
    public void Switching_RefreshesTheTextsAlreadyBound()
    {
        var label = new TextBlock();
        label.Bind(TextBlock.TextProperty, (Avalonia.Data.Binding)new TrExtension("Nav_Dashboard")
        {
            Converter = UpperCaseConverter.Instance
        }.ProvideValue(null!));
        var phrase = LocalizationService.Instance["Nav_Dashboard"];
        var upper = phrase.ToUpper(CultureInfo.CurrentCulture);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(upper, label.Text);

        InterfaceDesignService.Apply(InterfaceDesign.Enhanced);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(phrase, label.Text);

        InterfaceDesignService.Apply(InterfaceDesign.Default);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(upper, label.Text);
    }
}
