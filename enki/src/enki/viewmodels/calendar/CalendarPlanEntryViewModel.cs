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

public sealed partial class CalendarPlanEntryViewModel(DayCapacityPlanner.Slot slot) : ObservableObject
{
    public DayCapacityPlanner.Slot Slot { get; } = slot;
    [ObservableProperty] private bool _isSelected = true;
    public string Label => $"{Slot.StartLocal:t}–{Slot.EndLocal:t} · {Slot.Item.Title}";
}

