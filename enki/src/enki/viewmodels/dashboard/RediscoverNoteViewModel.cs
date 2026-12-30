using enki.Localization;
using enki.Models;

namespace enki.ViewModels;

/// <summary>Una nota que el bloque «Redescubrir» propone abrir.</summary>
public sealed class RediscoverNoteViewModel(NoteFile note, string label)
{
    public NoteFile Note { get; } = note;
    public string Title => Note.Title;
    public string Label { get; } = label;
    public string Preview => string.IsNullOrWhiteSpace(Note.Preview)
        ? LocalizationService.Instance["Notes_EmptyNotePreview"]
        : Note.Preview;
}

/// <summary>Opción de antigüedad mínima de la nota al azar.</summary>
public sealed record RediscoverAgeOption(int Days, string Label);
