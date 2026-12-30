using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using enki.Localization;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Un grupo de la barra lateral. Sin <see cref="Header"/> es el de Inicio, que no lleva rótulo.</summary>
public sealed record SidebarGroup(string? Header, IReadOnlyList<NavItemViewModel> Items, bool IsFirst)
{
    public bool HasHeader => Header is not null;

    /// <summary>Recurso del rótulo de cada sección; <c>null</c> para las que no lo llevan.</summary>
    internal static string? HeaderKey(AppPage page) => page switch
    {
        AppPage.Notes or AppPage.Files or AppPage.Sessions or AppPage.TagManager => "Nav_Group_Knowledge",
        AppPage.Kanban or AppPage.Calendar or AppPage.Habits or AppPage.Reminders => "Nav_Group_Planning",
        AppPage.Statistics or AppPage.Notifications => "Nav_Group_Activity",
        AppPage.Skills or AppPage.Assistant => "Nav_Group_Ai",
        AppPage.Trash => "Nav_Group_Administration",
        _ => null
    };

    /// <summary>Agrupa las secciones respetando el orden del usuario: dentro de cada grupo, el suyo, y los
    /// grupos según aparece su primera sección. Inicio, sin rótulo, va arriba, y Administración al final.</summary>
    internal static List<SidebarGroup> Build(IEnumerable<NavItemViewModel> items) => items
        .GroupBy(item => HeaderKey(item.Page))
        .OrderBy(group => group.Key is null ? 0 : group.Key == "Nav_Group_Administration" ? 2 : 1)
        .Select((group, index) => new SidebarGroup(
            group.Key is null ? null : LocalizationService.Instance[group.Key], group.ToList(), index == 0))
        .ToList();
}

/// <summary>Barra lateral de la mejorada (ver <c>EnhancedSidebar.axaml</c>).</summary>
public partial class EnhancedSidebar : UserControl
{
    private INotifyCollectionChanged? _watched;
    private bool _pending;

    public EnhancedSidebar()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch();
        AttachedToVisualTree += (_, _) => Watch();
        DetachedFromVisualTree += (_, _) => Unwatch();
    }

    private void Watch()
    {
        Unwatch();
        if (DataContext is not MainWindowViewModel vm) return;
        _watched = vm.NavItems;
        _watched.CollectionChanged += OnItemsChanged;
        Rebuild();
    }

    private void Unwatch()
    {
        if (_watched is not null) _watched.CollectionChanged -= OnItemsChanged;
        _watched = null;
    }

    // La lista se vacía y se rellena entera: se agrupa una sola vez, cuando ha terminado.
    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_pending) return;
        _pending = true;
        Dispatcher.UIThread.Post(Rebuild);
    }

    private void Rebuild()
    {
        _pending = false;
        if (DataContext is MainWindowViewModel vm) Groups.ItemsSource = SidebarGroup.Build(vm.NavItems);
    }
}
