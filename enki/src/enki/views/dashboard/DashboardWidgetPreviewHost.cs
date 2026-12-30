using Avalonia;
using Avalonia.Controls;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Hueco de la ventana de vista previa de widgets (Ajustes › Inicio): cada vez que cambia
/// <see cref="Section"/> monta una <see cref="DashboardView.CreateWidgetPreview"/> nueva con el
/// <see cref="Dashboard"/> real como contexto. Solo enseña: no recibe el puntero, para que pulsar un botón
/// del widget dentro de Ajustes no navegue ni cree nada.</summary>
public sealed class DashboardWidgetPreviewHost : Decorator
{
    public static readonly StyledProperty<DashboardViewModel?> DashboardProperty =
        AvaloniaProperty.Register<DashboardWidgetPreviewHost, DashboardViewModel?>(nameof(Dashboard));

    public static readonly StyledProperty<DashboardSectionViewModel?> SectionProperty =
        AvaloniaProperty.Register<DashboardWidgetPreviewHost, DashboardSectionViewModel?>(nameof(Section));

    static DashboardWidgetPreviewHost()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<DashboardWidgetPreviewHost>(false);
        FocusableProperty.OverrideDefaultValue<DashboardWidgetPreviewHost>(false);
    }

    public DashboardViewModel? Dashboard
    {
        get => GetValue(DashboardProperty);
        set => SetValue(DashboardProperty, value);
    }

    public DashboardSectionViewModel? Section
    {
        get => GetValue(SectionProperty);
        set => SetValue(SectionProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DashboardProperty || change.Property == SectionProperty)
            Child = Dashboard is { } dashboard && Section is { } section
                ? DashboardView.CreateWidgetPreview(dashboard, section)
                : null;
    }
}
