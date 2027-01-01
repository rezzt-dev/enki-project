using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.LogicalTree;
using Avalonia.Media;
using enki.Controls;
using enki.Localization;
using enki.ViewModels;
using static enki.Views.EnhancedLayout;

namespace enki.Views;

/// <summary>Calendario de la mejorada. Hereda la vista completa —arrastre, redimensionado, menús, diálogos y
/// atajos— y recoloca las piezas: cabecera de una fila, la navegación en una línea sobre la rejilla, el mes con
/// los chips que caben enteros y la agenda con su margen de 64.</summary>
public sealed class EnhancedCalendarView : CalendarView
{
    private const double SidebarWidth = 280;

    /// <summary>Alto de una casilla que no es de chips: su margen, el número y la separación.</summary>
    private const double MonthCellChrome = 29;

    /// <summary>Alto de un chip compacto con su separación.</summary>
    private const double MonthChipLine = 21;

    /// <summary>Por debajo de este ancho de columna, Semana no tiene sitio para las horas dentro del chip.</summary>
    private const double CompactColumnWidth = 130;

    /// <summary>El margen común de la mejorada; en 56 «Todo el día» no cabe en todos los idiomas.</summary>
    private const double HourGutter = 64;

    public EnhancedCalendarView()
    {
        ComposeHeader();
        ComposeContent();
        MonthGrid.SizeChanged += (_, e) => FitMonthCells(e.NewSize.Height);
        ContentColumn.SizeChanged += (_, _) => UpdateColumnDensity();
        DataContextChanged += (_, _) =>
        {
            FitMonthCells(MonthGrid.Bounds.Height);
            if (DataContext is CalendarViewModel vm) vm.WeekColumns.CollectionChanged += (_, _) => UpdateColumnDensity();
        };
    }

    private void ComposeHeader()
    {
        PageRoot.Margin = default;
        var header = new EnhancedCalendarHeader();

        Detach(ViewModes);
        // Las cuatro, sueltas: con la primera unida al grupo, en forma redondeada solo se redondeaba un lado.
        ViewModes.Children[0].Classes.Add("segment-detached");
        header.ViewsSlot.Child = ViewModes;
        Detach(HeaderActions);
        HeaderActions.Spacing = 8;
        CreateItemButton.ClearValue(HeightProperty);
        CreateItemButton.Classes.Add("header-action");
        header.ActionsSlot.Child = HeaderActions;

        // «Hoy» va con la navegación por fechas, no con la elección de vista.
        Detach(TodayGroup);
        PeriodBar.Children.Insert(3, TodayGroup);
        TodayGroup.Margin = new Thickness(8, 0, 0, 0);

        var grid = (Grid)HeaderBlock.Parent!;
        grid.Children.Remove(HeaderBlock);
        Grid.SetColumnSpan(header, 2);
        grid.Children.Add(header);
    }

    private void ComposeContent()
    {
        SidebarPanel.Width = SidebarWidth;
        SidebarPanel.Classes.Add("enhanced-sidebar");
        // La vista fija a mano el espaciado del mes del minicalendario: sin él manda el de los rótulos.
        foreach (var label in SidebarPanel.GetLogicalDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("eyebrow")))
            label.ClearValue(TextBlock.LetterSpacingProperty);

        ContentColumn.Margin = default;
        PeriodBar.Margin = default;
        ContentColumn.Children.Remove(PeriodBar);
        var bar = new Border { Child = PeriodBar };
        bar.Classes.Add("calendar-period-bar");
        ContentColumn.Children.Insert(0, bar);
        CalendarExportRoot.Margin = new Thickness(12, 8, 12, 12);

        foreach (var grid in new[] { HourHeader, AllDayRow, HourGrid })
            grid.ColumnDefinitions[0].Width = new GridLength(HourGutter);

        // La rejilla del mes reparte los píxeles exactos: sin restos que dejen la línea derecha doble.
        ((ItemsControl)MonthGrid.Child!).ItemsPanel = new FuncTemplate<Panel?>(() =>
        {
            var month = new SnappedUniformGrid { Rows = 6 };
            month.Bind(UniformGrid.ColumnsProperty, new Binding(nameof(CalendarViewModel.MonthGridColumns)));
            return month;
        });

        AgendaList.Margin = new Thickness(4, 0, 4, 8);
        var agenda = (Panel)AgendaEmptyNotice.Parent!;
        agenda.Children.Remove(AgendaEmptyNotice);
        agenda.Children.Add(new EnhancedCalendarAgendaEmpty());
    }

    private void FitMonthCells(double height)
    {
        if (DataContext is not CalendarViewModel vm || height <= 0) return;
        var free = height / 6 - MonthCellChrome;
        vm.MonthCellLines = Math.Max(1, (int)((free + 2) / MonthChipLine));
    }

    private void UpdateColumnDensity()
    {
        if (DataContext is not CalendarViewModel vm || vm.WeekColumns.Count == 0 || ContentColumn.Bounds.Width <= 0) return;
        var column = (ContentColumn.Bounds.Width - HourGutter) / vm.WeekColumns.Count;
        Classes.Set("compact-columns", column < CompactColumnWidth);
    }

    protected override void ArrangeChip(Control chip)
    {
        if (chip.DataContext is CalendarTimedItemViewModel)
            // La hora puede no caber en una columna estrecha: queda en la ayuda del chip.
            chip.Bind(ToolTip.TipProperty, new Binding("Item.ChipTooltip"));
        else if (chip.Classes.Contains("calendar-agenda-card"))
            MoveTimeToGutter((Grid)((Panel)((ContentControl)chip).Content!).Children[0]);
    }

    // Margen de 64 px: la hora (o «Todo el día») delante, y el contenido siempre en el mismo eje.
    private static void MoveTimeToGutter(Grid line)
    {
        var mark = (Control)line.Children[0];
        var icon = (Control)line.Children[1];
        var content = (Control)line.Children[2];
        var time = (TextBlock)line.Children[3];

        line.ColumnDefinitions = new ColumnDefinitions("64,3,Auto,*");
        Grid.SetColumn(mark, 1);
        Grid.SetColumn(icon, 2);
        Grid.SetColumn(content, 3);
        Grid.SetColumn(time, 0);
        time.Margin = new Thickness(8, 0);
        // Un intervalo parte por el guion en dos líneas: inicio arriba y fin debajo.
        time.TextWrapping = TextWrapping.Wrap;

        var allDay = new TextBlock
        {
            Text = LocalizationService.Instance["Calendar_WeekView_AllDayRowLabel"],
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Margin = new Thickness(8, 0),
        };
        allDay.Classes.Add("faint");
        allDay.Bind(IsVisibleProperty, new Binding(nameof(CalendarItemViewModel.IsAllDay)));
        line.Children.Add(allDay);
    }
}
