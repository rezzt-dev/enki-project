using Avalonia.Controls;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Paleta de comandos de la mejorada (ver <c>EnhancedCommandPalette.axaml</c>).</summary>
public partial class EnhancedCommandPalette : EnhancedPalette
{
    public EnhancedCommandPalette()
    {
        InitializeComponent();
        Listen();
    }

    protected override TextBox SearchField => Search;

    protected override void Close(MainWindowViewModel vm) => vm.CommandPalette.IsOpen = false;

    protected override void Move(MainWindowViewModel vm, int delta)
    {
        if (delta > 0) vm.CommandPalette.MoveSelectionDownCommand.Execute(null);
        else vm.CommandPalette.MoveSelectionUpCommand.Execute(null);
    }

    protected override void Run(MainWindowViewModel vm) => vm.CommandPalette.OpenSelectedCommand.Execute(null);
}
