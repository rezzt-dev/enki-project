using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using enki.ViewModels;

namespace enki.Views;

/// <summary>Intro y Espacio sobre una fila que hasta ahora solo atendía al puntero: carpetas, conversaciones,
/// agentes y resultados del árbol. Hace lo mismo que pulsarla. Lo activa un estilo de la interfaz mejorada, así
/// que la predeterminada no cambia.</summary>
public sealed class RowActivation : AvaloniaObject
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<RowActivation, Control, bool>("IsEnabled");

    static RowActivation() => IsEnabledProperty.Changed.AddClassHandler<Control>((row, _) =>
    {
        row.KeyDown -= OnKeyDown;
        if (GetIsEnabled(row)) row.KeyDown += OnKeyDown;
    });

    public static bool GetIsEnabled(Control row) => row.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(Control row, bool value) => row.SetValue(IsEnabledProperty, value);

    private static void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // Los botones de la fila atienden sus propias teclas: solo cuenta la fila con el foco.
        if (e.Handled || e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Enter or Key.Space) ||
            sender is not Control row || !ReferenceEquals(e.Source, row)) return;
        e.Handled = Activate(row);
    }

    private static bool Activate(Control row)
    {
        T? Owner<T>() where T : class => row.GetVisualAncestors().OfType<Control>()
            .Select(control => control.DataContext).OfType<T>().FirstOrDefault();

        switch (row.DataContext)
        {
            case NoteFolderViewModel { IsRenaming: false } folder when Owner<NotesViewModel>() is { } notes:
                notes.SelectFolderCommand.Execute(folder);
                return true;
            case NotesViewModel notes: // la fila de la raíz
                notes.SelectFolderCommand.Execute(null);
                return true;
            case FileFolderViewModel { IsRenaming: false } folder when Owner<FilesViewModel>() is { } files:
                files.SelectFolderCommand.Execute(folder);
                return true;
            case FilesViewModel files:
                files.SelectFolderCommand.Execute(null);
                return true;
            case FileTreeItemViewModel node when Owner<FilesViewModel>() is { } files:
                files.SelectTreeItemCommand.Execute(node);
                return true;
            case SkillFolderViewModel { IsRenaming: false } folder when Owner<SkillsViewModel>() is { } skills:
                skills.SelectFolderCommand.Execute(folder);
                return true;
            case SkillsViewModel skills:
                skills.SelectFolderCommand.Execute(null);
                return true;
            case SkillTreeItemViewModel { IsRenaming: false } node when Owner<SkillsViewModel>() is { } skills:
                skills.SelectTreeItemCommand.Execute(node);
                return true;
            case SkillViewModel skill when Owner<SkillsViewModel>() is { } skills:
                skills.SelectSkillCommand.Execute(skill);
                return true;
            case AiChatSessionItemViewModel chat when Owner<AssistantViewModel>() is { } assistant:
                assistant.SelectSessionCommand.Execute(chat);
                return true;
            case AiAgentItemViewModel agent when Owner<AssistantViewModel>() is { } assistant:
                assistant.StartChatWithAgentCommand.Execute(agent);
                return true;
            default:
                return false;
        }
    }
}
