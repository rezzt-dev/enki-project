using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>La búsqueda de la rejilla de Archivos enumera toda la raíz: va en segundo plano, y mientras llega se
/// siguen viendo los resultados anteriores.</summary>
public sealed partial class FilesViewModel
{
    private CancellationTokenSource? _listingCancellation;
    private long _listingEpoch;

    /// <summary>La búsqueda que esté en marcha, o una tarea ya terminada.</summary>
    public Task PendingReload { get; private set; } = Task.CompletedTask;

    private void CancelListing()
    {
        _listingCancellation?.Cancel();
        _listingCancellation = null;
        PendingReload = Task.CompletedTask;
    }

    private void SearchInBackground(string folderPath, string search)
    {
        // Lo que estuviera en pantalla antes de bloquear una sesión o descartar contenido no se conserva.
        if (_listingEpoch != _vaultService.ContentPurgeEpoch)
        {
            ClosePreviousCards();
            Files.Clear();
            BrowserItems.Clear();
        }

        PendingReload = SearchAsync(folderPath, search);
    }

    private async Task SearchAsync(string folderPath, string search)
    {
        using var cancellation = new CancellationTokenSource();
        _listingCancellation = cancellation;
        var token = cancellation.Token;
        var epoch = _vaultService.ContentPurgeEpoch;
        try
        {
            var all = await Task.Run(() => _vaultService.GetFilesRecursive(folderPath, token), token);
            if (token.IsCancellationRequested) return;
            if (epoch != _vaultService.ContentPurgeEpoch)
            {
                Reload();
                return;
            }

            ApplyListing(folderPath, search, all);
        }
        catch (OperationCanceledException)
        {
            // La sustituye otra búsqueda.
        }
        catch (Exception ex)
        {
            LogService.Error("La búsqueda de archivos falló", ex);
        }
        finally
        {
            if (ReferenceEquals(_listingCancellation, cancellation)) _listingCancellation = null;
        }
    }
}
