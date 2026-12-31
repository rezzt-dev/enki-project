using Avalonia.Controls;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Búsqueda global de la mejorada (ver <c>EnhancedGlobalSearch.axaml</c>).</summary>
public partial class EnhancedGlobalSearch : EnhancedPalette
{
    public EnhancedGlobalSearch()
    {
        InitializeComponent();
        Listen();
    }

    protected override TextBox SearchField => Search;

    protected override void Close(MainWindowViewModel vm) => vm.GlobalSearch.Close();

    protected override void Move(MainWindowViewModel vm, int delta) => vm.GlobalSearch.MoveSelection(delta);

    protected override void Run(MainWindowViewModel vm)
    {
        if (vm.GlobalSearch.SelectedResult is { } result) vm.GlobalSearchResultSelectedCommand.Execute(result);
    }
}
