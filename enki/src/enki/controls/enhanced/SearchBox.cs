using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using enki.Localization;
using Material.Icons;
using Material.Icons.Avalonia;

namespace enki.Controls;

/// <summary>Campo de búsqueda: lupa, botón para borrar cuando hay texto y Esc para borrarlo. Con el campo
/// vacío, Esc sigue su camino y cierra el desplegable o el diálogo que lo contenga.</summary>
public sealed class SearchBox : TextBox
{
    private readonly Button _clear;

    public SearchBox()
    {
        Classes.Add("search");
        InnerLeftContent = new MaterialIcon { Kind = MaterialIconKind.Magnify, Classes = { "search-lens" } };

        _clear = new Button
        {
            Classes = { "icon-btn", "search-clear" },
            Content = new MaterialIcon { Kind = MaterialIconKind.Close },
            IsVisible = false,
        };
        _clear.Click += (_, _) =>
        {
            Clear();
            Focus(NavigationMethod.Tab);
        };
        InnerRightContent = _clear;
    }

    protected override Type StyleKeyOverride => typeof(TextBox);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Localize();
        LocalizationService.Instance.PropertyChanged += OnLanguageChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LocalizationService.Instance.PropertyChanged -= OnLanguageChanged;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty || change.Property == IsReadOnlyProperty)
            _clear.IsVisible = !string.IsNullOrEmpty(Text) && !IsReadOnly;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !string.IsNullOrEmpty(Text) && !IsReadOnly)
        {
            Clear();
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    private void OnLanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Localize();

    private void Localize()
    {
        var label = LocalizationService.Instance["Common_ClearSearch"];
        ToolTip.SetTip(_clear, label);
        AutomationProperties.SetName(_clear, label);
    }
}
