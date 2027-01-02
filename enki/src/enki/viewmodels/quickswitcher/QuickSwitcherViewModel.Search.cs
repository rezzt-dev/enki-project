using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>La búsqueda del selector rápido va fuera del hilo de interfaz: cada tecla cancela la anterior y los
/// resultados que había siguen en pantalla hasta que llegan los nuevos.</summary>
public sealed partial class QuickSwitcherViewModel
{
    /// <summary>Espera antes de buscar mientras se escribe, para no leer el vault por cada tecla de una ráfaga.
    /// Queda muy por debajo de los 50 ms que puede tardar en responder una pulsación.</summary>
    private static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(20);

    private CancellationTokenSource? _searchCancellation;
    private bool _searchPending;
    private bool _openWhenReady;

    /// <summary>La búsqueda que esté en marcha, o una tarea ya terminada.</summary>
    public Task PendingSearch { get; private set; } = Task.CompletedTask;

    private void StartSearch(TimeSpan pause)
    {
        CancelSearch();
        _searchPending = true;
        PendingSearch = SearchAsync(SearchText.Trim(), pause);
    }

    private void CancelSearch()
    {
        _searchCancellation?.Cancel();
        _searchCancellation = null;
        _searchPending = false;
        _openWhenReady = false;
        PendingSearch = Task.CompletedTask;
    }

    /// <summary>Sin consulta, las notas más recientes del vault entero; con consulta, el conjunto que
    /// devuelve <see cref="NoteSearchService"/> reordenado por el scoring difuso de título que este
    /// switcher ya usaba.
    ///
    /// <para>La lista de partida es ahora <see cref="VaultService.GetAllNotesAcrossVault"/> y no
    /// <c>GetAllNotesRecursive(VaultPath)</c>: aquel recorrido excluye <c>.sessions/</c>, así que las notas
    /// guardadas dentro de una sesión nunca aparecían en Ctrl+P. Y el filtro por contenido ya no mira
    /// <see cref="NoteFile.Preview"/> (160 caracteres) sino el cuerpo completo de cada nota.</para></summary>
    private async Task SearchAsync(string query, TimeSpan pause)
    {
        using var cancellation = new CancellationTokenSource();
        _searchCancellation = cancellation;
        var token = cancellation.Token;
        try
        {
            if (pause > TimeSpan.Zero) await Task.Delay(pause, token);

            var epoch = _vaultService.ContentPurgeEpoch;
            var (notes, hits) = await Task.Run(() => query.Length == 0
                ? (_vaultService.GetAllNotesAcrossVault(token), null)
                : ((List<NoteFile>?)null, _noteSearchService.Search(query, maxResults: 200, token: token)), token);

            if (token.IsCancellationRequested) return;
            // Se bloqueó o descartó contenido mientras se leía: lo leído ya no vale.
            if (epoch != _vaultService.ContentPurgeEpoch)
            {
                Results.Clear();
                StartSearch(TimeSpan.Zero);
                return;
            }

            Publish(query, notes, hits);
        }
        catch (OperationCanceledException)
        {
            // La sustituye otra búsqueda.
        }
        catch (Exception ex)
        {
            LogService.Error("La búsqueda del selector rápido falló", ex);
            if (ReferenceEquals(_searchCancellation, cancellation))
            {
                _searchPending = false;
                _openWhenReady = false;
            }
        }
        finally
        {
            if (ReferenceEquals(_searchCancellation, cancellation)) _searchCancellation = null;
        }
    }

    /// <summary>En el hilo de interfaz: las fijadas se consultan aquí y ordenar es barato.</summary>
    private void Publish(string query, List<NoteFile>? notes, List<NoteSearchHit>? hits)
    {
        using var span = InteractionTrace.Measure("SelectorRápido.Buscar");
        var isPinned = IsPinnedNote ?? (_ => false);
        var ranked = hits is null
            ? (notes ?? []).OrderByDescending(n => isPinned(n.FullPath)).ThenByDescending(n => n.ModifiedUtc)
            : RankHits(hits, query, isPinned);

        Results.Clear();
        SelectedIndex = 0;
        foreach (var note in ranked.Take(20))
            Results.Add(new QuickSwitcherItemViewModel(note) { IsPinned = isPinned(note.FullPath) });
        if (Results.Count > 0) Results[0].IsSelected = true;

        _searchPending = false;
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(ShowPrompt));

        if (!_openWhenReady) return;
        _openWhenReady = false;
        OpenSelected();
    }
}
