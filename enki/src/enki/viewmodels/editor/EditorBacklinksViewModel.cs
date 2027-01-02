using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using enki.Localization;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Lo que enseña el panel de enlaces de una nota, calculado fuera del hilo de interfaz.</summary>
internal sealed record EditorLinksSnapshot(NoteFile Note, IReadOnlyList<EditorBacklink> Backlinks,
    IReadOnlyList<RelatedNote> Related, IReadOnlyList<UnlinkedMention> Mentions);

/// <summary>Panel «enlaces» del editor: enlaces entrantes (<see cref="Items"/>), notas relacionadas por
/// etiquetas y enlaces compartidos (<see cref="Related"/>) y menciones sin enlazar
/// (<see cref="Mentions"/>). Los tres bloques salen del mismo barrido del vault.</summary>
public sealed partial class EditorBacklinksViewModel : ObservableObject
{
    private readonly VaultService _vaultService;
    private readonly Action<NoteFile> _onOpenNote;
    private readonly Action<string>? _insertWikiLink;
    private readonly NotificationService? _notificationService;
    private readonly Action _requestRefresh;
    private NoteFile _currentNote;

    public ObservableCollection<EditorBacklink> Items { get; } = [];
    public ObservableCollection<RelatedNote> Related { get; } = [];
    public ObservableCollection<UnlinkedMention> Mentions { get; } = [];

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private bool _hasRelated;

    [ObservableProperty]
    private bool _hasMentions;

    /// <param name="requestRefresh">Pide a la pestaña que vuelva a calcular el panel (ver
    /// <c>EditorViewModel.Links.cs</c>): este viewmodel no recorre el vault por su cuenta.</param>
    public EditorBacklinksViewModel(NoteFile note, VaultService vaultService, Action<NoteFile> onOpenNote,
        Action<string>? insertWikiLink = null, NotificationService? notificationService = null,
        Action? requestRefresh = null)
    {
        _vaultService = vaultService;
        _onOpenNote = onOpenNote;
        _insertWikiLink = insertWikiLink;
        _notificationService = notificationService;
        _requestRefresh = requestRefresh ?? (() => { });
        _currentNote = note;
    }

    /// <summary>Calcula los tres bloques sobre un recorrido ya hecho. No toca nada observable: sirve fuera del
    /// hilo de interfaz. Las notas relacionadas y las menciones salen de ese mismo barrido.</summary>
    internal static EditorLinksSnapshot Compute(List<(NoteFile Note, string Content)> notes, NoteLinkIndex index,
        NoteFile currentNote, CancellationToken token)
    {
        var backlinks = EditorBacklinksService.FindBacklinks(notes, currentNote, index, token);
        token.ThrowIfCancellationRequested();
        var related = NoteRelationsService.FindRelated(notes, currentNote, index: index, token: token);
        token.ThrowIfCancellationRequested();
        var mentions = NoteRelationsService.FindUnlinkedMentions(notes, currentNote, index: index, token: token);
        return new EditorLinksSnapshot(currentNote, backlinks, related, mentions);
    }

    /// <summary>Pinta un cálculo de <see cref="Compute"/>. La nota que trae es la vigente entonces: la
    /// resolución es por ruta, y la de antes de un renombrado no encajaría con nada.</summary>
    internal void Publish(EditorLinksSnapshot snapshot)
    {
        _currentNote = snapshot.Note;
        Replace(Items, snapshot.Backlinks);
        IsEmpty = Items.Count == 0;
        Replace(Related, snapshot.Related);
        HasRelated = Related.Count > 0;
        Replace(Mentions, snapshot.Mentions);
        HasMentions = Mentions.Count > 0;
    }

    private static void Replace<T>(ObservableCollection<T> target, IReadOnlyList<T> items)
    {
        if (target.Count == items.Count && target.SequenceEqual(items)) return;
        target.Clear();
        foreach (var item in items) target.Add(item);
    }

    [RelayCommand]
    private void Open(EditorBacklink backlink)
    {
        var note = _vaultService.GetNote(backlink.FullPath);
        if (note is not null) _onOpenNote(note);
    }

    [RelayCommand]
    private void OpenRelated(RelatedNote related)
    {
        var note = _vaultService.GetNote(related.FullPath);
        if (note is not null) _onOpenNote(note);
    }

    [RelayCommand]
    private void OpenMention(UnlinkedMention mention)
    {
        var note = _vaultService.GetNote(mention.FullPath);
        if (note is not null) _onOpenNote(note);
    }

    /// <summary>Añade al final de la nota activa un wikilink a la nota relacionada. Pasa por el documento
    /// del editor, así que el guardado, el historial y la detección de conflictos son los de siempre.</summary>
    [RelayCommand]
    private void LinkRelated(RelatedNote related)
    {
        if (_insertWikiLink is null || related.LinkName is null) return;
        _insertWikiLink(related.LinkName);
        Related.Remove(related);
        HasRelated = Related.Count > 0;
    }

    /// <summary>Convierte la mención en <c>[[enlace]]</c> dentro de la otra nota. La escritura es
    /// comprobada: si la nota cambió fuera de Enki desde que se leyó, no se toca y se avisa.</summary>
    [RelayCommand]
    private void LinkMention(UnlinkedMention mention)
    {
        try
        {
            var changed = _vaultService.LinkMention(mention, _currentNote);
            if (changed)
            {
                Push("Notification_MentionLinked_Message", NotificationSeverity.Success, mention.Title);
            }
            else
            {
                Push("Notification_MentionLinkOutdated_Message", NotificationSeverity.Info, mention.Title);
            }
        }
        catch (ExternalModificationException)
        {
            Push("Notification_MentionLinkConflict_Message", NotificationSeverity.Warning, mention.Title);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
        {
            LogService.Error($"No se pudo enlazar la mención en '{mention.FullPath}'", ex);
            Push("Notification_MentionLinkFailed_Message", NotificationSeverity.Error, mention.Title);
        }

        _requestRefresh();
    }

    private void Push(string messageKey, NotificationSeverity severity, string noteTitle) =>
        _notificationService?.PushLocalized(
            LocalizedTextFormatter.Format("Notification_MentionLink_Title"),
            LocalizedTextFormatter.Format(messageKey, noteTitle),
            severity);
}
