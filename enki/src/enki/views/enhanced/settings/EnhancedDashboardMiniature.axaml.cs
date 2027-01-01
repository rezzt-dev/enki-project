using System.ComponentModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using enki.Services;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Miniatura de Inicio para Ajustes en la mejorada (ver el XAML). Aquí solo se reparten las tarjetas
/// de fábrica entre las dos columnas, con el mismo orden que usa la página.</summary>
public partial class EnhancedDashboardMiniature : UserControl
{
    /// <summary>Tarjetas que se dibujan solo con líneas de texto.</summary>
    public static readonly FuncValueConverter<string?, bool> HasNoShape =
        new(key => key is not ("Today" or "BoardTasks" or "QuickAccess" or "Vault" or "Sessions"));

    private SettingsViewModel? _viewModel;

    public EnhancedDashboardMiniature()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Observe();
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Observe();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= Changed;
        _viewModel = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void Observe()
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= Changed;
        _viewModel = DataContext as SettingsViewModel;
        if (_viewModel is not null) _viewModel.PropertyChanged += Changed;
        Arrange();
    }

    // El resumen de Inicio se recalcula tras cada cambio de secciones, orden o plantilla.
    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.IsFactoryDashboard)) Arrange();
    }

    private void Arrange()
    {
        if (_viewModel is not { } vm) return;
        Lead.ItemsSource = Column(vm, DashboardLayoutEngine.FactoryLeadOrder);
        Aside.ItemsSource = Column(vm, DashboardLayoutEngine.FactoryAsideOrder);
    }

    private static DashboardSectionConfigViewModel[] Column(SettingsViewModel vm,
        System.Collections.Generic.IReadOnlyList<string> order) =>
        order.Select(key => vm.DashboardSections.FirstOrDefault(s => s.Key == key && s.IsVisible))
            .OfType<DashboardSectionConfigViewModel>().ToArray();
}
