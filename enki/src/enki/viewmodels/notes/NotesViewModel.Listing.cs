using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Los listados de Documentos que leen muchas notas (búsqueda por texto y subcarpetas) se calculan en
/// segundo plano. Mientras llegan se siguen viendo los resultados anteriores, y una consulta nueva cancela la
/// que estuviera en marcha.</summary>
public sealed partial class NotesViewModel
{
    private CancellationTokenSource? _listingCancellation;
    private CancellationTokenSource? _simpleSearchCancellation;
    private long _listingEpoch;
    private long _simpleSearchEpoch;
    private bool _simpleSearchPending;

    /// <summary>Etiquetas de una consulta guardada a la espera del listado.</summary>
    private IReadOnlyList<string>? _tagsToSelect;

    /// <summary>La recarga de la rejilla que esté en marcha, o una tarea ya terminada.</summary>
    public Task PendingReload { get; private set; } = Task.CompletedTask;

    /// <summary>La búsqueda de la vista simplificada que esté en marcha, o una tarea ya terminada.</summary>
    public Task PendingSimpleSearch { get; private set; } = Task.CompletedTask;

    private bool NeedsBackgroundListing => !string.IsNullOrWhiteSpace(SearchText) || QueryIncludeSubfolders;

    private void CancelListing()
    {
        _listingCancellation?.Cancel();
        _listingCancellation = null;
        PendingReload = Task.CompletedTask;
    }

    private void CancelSimpleSearch()
    {
        _simpleSearchCancellation?.Cancel();
        _simpleSearchCancellation = null;
        _simpleSearchPending = false;
        PendingSimpleSearch = Task.CompletedTask;
    }

    /// <summary>Retira al momento lo que ya no existe: con una búsqueda en marcha, el listado nuevo tarda.</summary>
    private void RemoveListedCard(string notePath)
    {
        foreach (var card in Notes.Where(c => VaultService.PathsEqual(c.Note.FullPath, notePath)).ToList())
        {
            Notes.Remove(card);
            BrowserItems.Remove(card);
        }

        foreach (var card in SimpleSearchResults.Where(c => VaultService.PathsEqual(c.Note.FullPath, notePath)).ToList())
            SimpleSearchResults.Remove(card);
    }

    private void RefreshListingInBackground()
    {
        CancelListing();
        // Lo que estuviera en pantalla antes de bloquear una sesión o descartar contenido no se conserva.
        if (_listingEpoch != _vaultService.ContentPurgeEpoch)
        {
            Notes.Clear();
            BrowserItems.Clear();
            _listedNotes.Clear();
        }

        PendingReload = ListInBackgroundAsync(CurrentFolderPath, SearchText, QueryIncludeSubfolders, CurrentQuery());
    }

    private async Task ListInBackgroundAsync(string folder, string search, bool includeSubfolders, NoteQuery query)
    {
        using var cancellation = new CancellationTokenSource();
        _listingCancellation = cancellation;
        var token = cancellation.Token;
        var epoch = _vaultService.ContentPurgeEpoch;
        try
        {
            var (all, filtered) = await Task.Run(() =>
            {
                var listed = includeSubfolders
                    ? _vaultService.GetAllNotesRecursive(folder, token)
                    : _vaultService.GetNotes(folder);
                IEnumerable<NoteFile> matches = string.IsNullOrWhiteSpace(search)
                    ? listed
                    : (includeSubfolders
                        ? _noteSearchService.SearchTree(folder, search, token: token)
                        : _noteSearchService.SearchFolder(folder, search, token: token)).Select(h => h.Note);
                return (listed, NoteQueryService.Filter(matches, query).ToList());
            }, token);

            if (token.IsCancellationRequested) return;
            // Se bloqueó o descartó contenido mientras se leía: lo leído ya no vale.
            if (epoch != _vaultService.ContentPurgeEpoch)
            {
                Reload();
                return;
            }

            ApplyListing(query, all, filtered);
        }
        catch (OperationCanceledException)
        {
            // La sustituye otra consulta.
        }
        catch (Exception ex)
        {
            LogService.Error("No se pudo listar las notas", ex);
        }
        finally
        {
            if (ReferenceEquals(_listingCancellation, cancellation)) _listingCancellation = null;
        }
    }

    private async Task SearchSimpleInBackgroundAsync(string root, string search)
    {
        using var cancellation = new CancellationTokenSource();
        _simpleSearchCancellation = cancellation;
        var token = cancellation.Token;
        var epoch = _vaultService.ContentPurgeEpoch;
        try
        {
            var matches = await Task.Run(
                () => _noteSearchService.SearchTree(root, search, maxResults: 200, token: token), token);

            if (token.IsCancellationRequested) return;
            if (epoch != _vaultService.ContentPurgeEpoch)
            {
                ReloadSimpleSearch();
                return;
            }

            _simpleSearchPending = false;
            _simpleSearchEpoch = epoch;
            SimpleSearchResults.Clear();
            foreach (var hit in matches) SimpleSearchResults.Add(new NoteCardViewModel(hit.Note));
            UpdateCutAppearance();
            ApplyPinnedState();
            OnPropertyChanged(nameof(ShowSimpleSearchEmptyState));
        }
        catch (OperationCanceledException)
        {
            // La sustituye otra consulta.
        }
        catch (Exception ex)
        {
            LogService.Error("La búsqueda de la vista simplificada falló", ex);
        }
        finally
        {
            if (ReferenceEquals(_simpleSearchCancellation, cancellation)) _simpleSearchCancellation = null;
        }
    }
}
