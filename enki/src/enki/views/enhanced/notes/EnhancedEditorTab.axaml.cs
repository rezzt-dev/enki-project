using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace enki.Views;

/// <summary>Una pestaña de la mejorada. Sabe si es la última, la que queda junto a «+»: sin elegir no lleva
/// línea a la derecha.</summary>
public sealed partial class EnhancedEditorTab : UserControl
{
    private ItemsSourceView? _tabs;

    public EnhancedEditorTab()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => MarkLast();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _tabs = this.FindAncestorOfType<ItemsControl>()?.ItemsView;
        if (_tabs is not null) _tabs.CollectionChanged += OnTabsChanged;
        MarkLast();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_tabs is not null) _tabs.CollectionChanged -= OnTabsChanged;
        _tabs = null;
    }

    private void OnTabsChanged(object? sender, NotifyCollectionChangedEventArgs e) => MarkLast();

    private void MarkLast() => Tab.Classes.Set("last",
        _tabs is { Count: > 0 } tabs && ReferenceEquals(tabs.GetAt(tabs.Count - 1), DataContext));
}
