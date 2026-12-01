using CommunityToolkit.Mvvm.ComponentModel;
using enki.Models;

namespace enki.ViewModels;

public sealed partial class QuickSwitcherItemViewModel : ObservableObject
{
    public NoteFile Note { get; }

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>La nota está fijada (FC-01): se marca con una chincheta en la lista.</summary>
    public bool IsPinned { get; init; }

    public string Title => Note.Title;
    public string Preview => Note.Preview;

    public QuickSwitcherItemViewModel(NoteFile note)
    {
        Note = note;
    }
}
