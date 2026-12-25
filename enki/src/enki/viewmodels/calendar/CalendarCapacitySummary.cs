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
    /// <summary>«1,5/9 h»: carga y capacidad en horas para las siete columnas de Semana. «h» es el símbolo
    /// internacional de la hora, común a todos los idiomas de la interfaz.</summary>
    public string CompactLabel => string.Format(CultureInfo.CurrentCulture, "{0:0.#}/{1:0.#} h",
        Balance.LoadMinutes / 60d, Balance.CapacityMinutes / 60d);

    /// <summary>Balance completo, con el aviso si lo hay, para la ayuda y los lectores de pantalla.</summary>
    public string Details => ShowWarning ? $"{Label}\n{FreeLabel}\n{Warning}" : $"{Label}\n{FreeLabel}";
    public bool ShowWarning => WarningsEnabled && (Balance.IsOverloaded || Balance.HasOverlaps);
    public string Warning => LocalizationService.Instance[Balance.IsOverloaded
        ? "Calendar_Capacity_Overload" : "Calendar_Capacity_Overlap"];
}

