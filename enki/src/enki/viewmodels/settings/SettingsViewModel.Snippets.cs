using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Ajustes › Editor › Snippets (FC-04): lista de abreviaturas del vault y un formulario para crear,
/// editar, renombrar o borrar cada una. Los snippets son archivos de <c>&lt;vault&gt;/.enki/snippets/</c>,
/// así que no hay nada que migrar ni copiar: esta pantalla solo lee y escribe esos archivos.</summary>
public sealed partial class SettingsViewModel
{
    private SnippetService? _snippetService;
    private SnippetService Snippets => _snippetService ??= new SnippetService(_vaultService);

    public ObservableCollection<Snippet> SnippetItems { get; } = [];

    /// <summary>Snippet abierto en el formulario; null mientras se crea uno nuevo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingSnippet))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSnippetCommand))]
    private Snippet? _selectedSnippet;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveSnippetCommand))]
    private string _snippetName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveSnippetCommand))]
    private string _snippetContent = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSnippetError))]
    private string _snippetError = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSnippetStatus))]
    private string _snippetStatus = string.Empty;

    public bool HasSnippetError => SnippetError.Length > 0;
    public bool HasSnippetStatus => SnippetStatus.Length > 0;
    public bool IsEditingSnippet => SelectedSnippet is not null;
    public bool HasSnippets => SnippetItems.Count > 0;
    public bool CanManageSnippets => Snippets.IsAvailable;

    /// <summary>Alimenta el buscador de Ajustes con las abreviaturas del usuario.</summary>
    public string SnippetsSearchText => string.Join("\n", SnippetItems.Select(s => SnippetService.TriggerPrefix + s.Name));

    /// <summary>Relee la carpeta. Se llama al abrir Ajustes y al cambiar de vault; conserva el snippet abierto
    /// si sigue existiendo.</summary>
    internal void ReloadSnippets()
    {
        var selected = SelectedSnippet?.Name;
        SnippetItems.Clear();
        try
        {
            foreach (var snippet in Snippets.List()) SnippetItems.Add(snippet);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Warning("No se pudo leer la carpeta de snippets", ex);
        }
        var match = SnippetItems.FirstOrDefault(s => s.Name == selected);
        if (match is null) ClearSnippetForm();
        else SelectedSnippet = match;
        OnPropertyChanged(nameof(HasSnippets));
        OnPropertyChanged(nameof(CanManageSnippets));
        OnPropertyChanged(nameof(SnippetsSearchText));
    }

    partial void OnSelectedSnippetChanged(Snippet? value)
    {
        SnippetError = string.Empty;
        SnippetStatus = string.Empty;
        if (value is null) return;
        SnippetName = value.Name;
        SnippetContent = value.Content;
    }

    private void ClearSnippetForm()
    {
        SelectedSnippet = null;
        SnippetName = string.Empty;
        SnippetContent = string.Empty;
        SnippetError = string.Empty;
    }

    [RelayCommand]
    private void NewSnippet()
    {
        ClearSnippetForm();
        SnippetStatus = string.Empty;
    }

    private bool CanSaveSnippet() => SnippetName.Trim().TrimStart(SnippetService.TriggerPrefix).Length > 0 && SnippetContent.Length > 0;

    [RelayCommand(CanExecute = nameof(CanSaveSnippet))]
    private void SaveSnippet()
    {
        var name = SnippetName.Trim().TrimStart(SnippetService.TriggerPrefix);
        if (!SnippetService.IsValidName(name))
        {
            SnippetError = LocalizationService.Instance["Settings_Snippets_Error_InvalidName"];
            return;
        }
        try
        {
            var saved = Snippets.Save(SelectedSnippet?.Name, name, SnippetContent);
            ReloadSnippets();
            SelectedSnippet = SnippetItems.FirstOrDefault(s => s.Name == saved.Name);
            SnippetStatus = string.Format(System.Globalization.CultureInfo.CurrentCulture,
                LocalizationService.Instance["Settings_Snippets_Saved"], SnippetService.TriggerPrefix + saved.Name);
        }
        catch (DuplicateSnippetException)
        {
            SnippetError = LocalizationService.Instance["Settings_Snippets_Error_Duplicate"];
        }
        catch (ArgumentException)
        {
            SnippetError = LocalizationService.Instance["Settings_Snippets_Error_TooLong"];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or VaultUnavailableException)
        {
            LogService.Warning("No se pudo guardar el snippet", ex);
            SnippetError = LocalizedTextFormatter.Resolve(VaultFailureReasons.DescribeLocalized(ex));
        }
    }

    private bool CanDeleteSnippet() => SelectedSnippet is not null;

    [RelayCommand(CanExecute = nameof(CanDeleteSnippet))]
    private void DeleteSnippet()
    {
        if (SelectedSnippet is not { } snippet) return;
        try
        {
            Snippets.Delete(snippet.Name);
            ClearSnippetForm();
            ReloadSnippets();
            SnippetStatus = string.Format(System.Globalization.CultureInfo.CurrentCulture,
                LocalizationService.Instance["Settings_Snippets_Deleted"], SnippetService.TriggerPrefix + snippet.Name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Warning("No se pudo borrar el snippet", ex);
            SnippetError = LocalizedTextFormatter.Resolve(VaultFailureReasons.DescribeLocalized(ex));
        }
    }

    /// <summary>Abre la carpeta de snippets en el explorador del sistema, creándola si aún no existía.</summary>
    [RelayCommand]
    private void OpenSnippetsFolder()
    {
        if (!Snippets.IsAvailable) return;
        try
        {
            Directory.CreateDirectory(Snippets.Directory);
            FolderOpener.Open(Snippets.Directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Error("No se pudo abrir la carpeta de snippets", ex);
            _notificationService.PushLocalized(
                LocalizedTextFormatter.Format("Notification_VaultWriteFailed_Title"),
                VaultFailureReasons.DescribeLocalized(ex),
                Models.NotificationSeverity.Error);
        }
    }
}
