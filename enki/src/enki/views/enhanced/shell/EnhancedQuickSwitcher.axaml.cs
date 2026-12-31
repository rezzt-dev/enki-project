using Avalonia.Controls;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Selector rápido de notas de la mejorada (ver <c>EnhancedQuickSwitcher.axaml</c>).</summary>
public partial class EnhancedQuickSwitcher : EnhancedPalette
{
    public EnhancedQuickSwitcher()
    {
        InitializeComponent();
        Listen();
    }

    protected override TextBox SearchField => Search;

    protected override void Close(MainWindowViewModel vm) => vm.QuickSwitcher.IsOpen = false;

    protected override void Move(MainWindowViewModel vm, int delta)
    {
        if (delta > 0) vm.QuickSwitcher.MoveSelectionDownCommand.Execute(null);
        else vm.QuickSwitcher.MoveSelectionUpCommand.Execute(null);
    }

    protected override void Run(MainWindowViewModel vm) => vm.QuickSwitcher.OpenSelectedCommand.Execute(null);
}
