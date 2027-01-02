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

    /// <summary>Filas que enseña el selector.</summary>
    private const int ResultLimit = 20;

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

    /// <summary>El vault ha cambiado desde fuera: la siguiente búsqueda lo vuelve a recorrer.</summary>
    public void ForgetNotes() => _openNotes.Forget();

    /// <summary>Sin consulta, las notas más recientes del vault entero; con consulta, el conjunto que
    /// devuelve <see cref="NoteSearchService"/> reordenado por el scoring difuso de título que este
    /// switcher ya usaba.
    ///
    /// <para>La lista de partida es la de <see cref="VaultService.SnapshotAllNotesAcrossVault"/> y no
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
            var notes = await _openNotes.GetAsync().WaitAsync(token);
            if (IsOutdated(epoch, token)) return;

            if (query.Length == 0)
            {
                Publish(ByRecency(notes), extend: false);
                return;
            }

            // Primero lo que ya se sabe sin abrir archivos; lo que aparezca en los cuerpos va detrás.
            var known = await Task.Run(() => NoteSearchService.SearchTitlesAndTags(notes, query, 200), token);
            if (IsOutdated(epoch, token)) return;
            if (known.Count > 0) Publish(RankHits(known, query, IsPinned), extend: false);
            if (known.Count >= ResultLimit) return;

            var hits = await Task.Run(() => _noteSearchService.Search(notes, query, 200, token), token);
            if (IsOutdated(epoch, token)) return;
            Publish(RankHits(hits, query, IsPinned), extend: known.Count > 0);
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

    private bool IsPinned(string path) => IsPinnedNote?.Invoke(path) ?? false;

    private IEnumerable<NoteFile> ByRecency(IEnumerable<NoteFile> notes) =>
        notes.OrderByDescending(n => IsPinned(n.FullPath)).ThenByDescending(n => n.ModifiedUtc);

    /// <summary>Si lo leído ya no sirve. Cuando se bloqueó o descartó contenido mientras tanto, además se
    /// retira lo que hubiera en pantalla y se vuelve a buscar.</summary>
    private bool IsOutdated(long epoch, CancellationToken token)
    {
        if (token.IsCancellationRequested) return true;
        if (epoch == _vaultService.ContentPurgeEpoch) return false;
        Results.Clear();
        StartSearch(TimeSpan.Zero);
        return true;
    }

    /// <summary>En el hilo de interfaz: las fijadas se consultan aquí y ordenar es barato.</summary>
    /// <param name="extend">Añade debajo de lo ya publicado para esta consulta, sin mover la selección.</param>
    private void Publish(IEnumerable<NoteFile> ranked, bool extend)
    {
        using var span = InteractionTrace.Measure("SelectorRápido.Buscar");
        if (!extend)
        {
            Results.Clear();
            SelectedIndex = 0;
        }

        var shown = Results.Select(item => item.Note.FullPath).ToHashSet(StringComparer.Ordinal);
        foreach (var note in ranked.Where(n => !shown.Contains(n.FullPath)).Take(ResultLimit - Results.Count))
            // Copia: con la consulta vacía son las instancias del catálogo, y abrirlas las haría editables.
            Results.Add(new QuickSwitcherItemViewModel(note.Clone()) { IsPinned = IsPinned(note.FullPath) });
        if (Results.Count > 0 && !extend) Results[0].IsSelected = true;

        _searchPending = false;
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(ShowPrompt));

        if (!_openWhenReady) return;
        _openWhenReady = false;
        OpenSelected();
    }
}
