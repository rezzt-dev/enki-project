using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Presentación del balance, independiente de los filtros de la rejilla para no ocultar carga.</summary>
public sealed record CalendarCapacitySummary(DayCapacityPlanner.Balance Balance, bool WarningsEnabled)
{
    public string Label => string.Format(CultureInfo.CurrentCulture,
        LocalizationService.Instance["Calendar_Capacity_Balance"], Balance.LoadMinutes, Balance.CapacityMinutes);
    public string FreeLabel => string.Format(CultureInfo.CurrentCulture,
        LocalizationService.Instance["Calendar_Capacity_Free"], Balance.FreeMinutes);
    public bool ShowWarning => WarningsEnabled && (Balance.IsOverloaded || Balance.HasOverlaps);
    public string Warning => LocalizationService.Instance[Balance.IsOverloaded
        ? "Calendar_Capacity_Overload" : "Calendar_Capacity_Overlap"];
}

