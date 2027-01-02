using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Enlaces de la pestaña: los destinos contra los que se resuelven sus wikilinks y el panel de
/// enlaces, relacionadas y menciones. Los dos salen de un mismo recorrido del vault que se hace siempre fuera
/// del hilo de interfaz, porque con miles de notas dura segundos.
///
/// <para>Nada espera por él: abrir, escribir y guardar siguen sin los enlaces, que llegan después. Dentro de
/// la aplicación solo recorre el vault la pestaña activa, y el panel solo se calcula mientras está a la
/// vista.</para></summary>
public sealed partial class EditorViewModel
{
    private readonly bool _linksOnDemand;
    private NoteLinkIndex? _linkScope;
    private CancellationTokenSource? _linksCancellation;
    private bool _scopeStale = true;
    private bool _panelStale = true;
    private bool _linksRunning;

    /// <summary>El recorrido en curso o, si no hay ninguno, el último.</summary>
    public Task PendingLinks { get; private set; } = Task.CompletedTask;

    /// <summary>Las notas contra las que se resuelven los wikilinks; null hasta que termina el primer
    /// recorrido.</summary>
    public NoteLinkIndex? LinkScope => _linkScope;

    /// <summary>Todas las notas del vault (raíz y sesiones desbloqueadas) que ve <see cref="LinkScope"/>. No
    /// se recalculan al escribir: solo cambian cuando esta pestaña renombra, restaura o recarga su
    /// nota.</summary>
    public IReadOnlyList<NoteFile> WikiLinkScopeNotes => _linkScope?.Notes ?? [];

    /// <summary>Han llegado destinos nuevos: la vista vuelve a pintar los enlaces y las transclusiones.</summary>
    public event Action? LinkScopeChanged;

    private bool NeedsLinkScope => !_linksOnDemand || IsActive;

    private bool IsLinksPanelOnScreen => !_linksOnDemand || (IsActive && SidePanelWidth > 0
        && (ActiveSidePanelTab == "Backlinks" || InterfaceDesignService.Current == InterfaceDesign.Enhanced));

    private bool HasWantedLinkWork => (_scopeStale && NeedsLinkScope) || (_panelStale && IsLinksPanelOnScreen);

    private void InvalidateLinks(bool scope = false, bool panel = true)
    {
        _scopeStale |= scope;
        _panelStale |= panel;
        PumpLinks();
    }

    /// <summary>Arranca el recorrido si hay algo pendiente que ahora se vea y no hay otro en marcha. Con uno en
    /// marcha no hace falta: lo recoge al terminar.</summary>
    private void PumpLinks()
    {
        if (IsClosed || _linksRunning || Backlinks is null || !HasWantedLinkWork) return;
        PendingLinks = RunLinksAsync();
    }

    private void CancelLinks()
    {
        if (!_linksRunning) return;
        _scopeStale = _panelStale = true;
        _linksCancellation?.Cancel();
    }

    private async Task RunLinksAsync()
    {
        _linksRunning = true;
        try
        {
            while (!IsClosed && HasWantedLinkWork)
            {
                using var cancellation = new CancellationTokenSource();
                _linksCancellation = cancellation;
                var token = cancellation.Token;
                var withPanel = _panelStale && IsLinksPanelOnScreen;
                _scopeStale = false;
                if (withPanel) _panelStale = false;
                var note = Note.Clone();
                var epoch = _vaultService.ContentPurgeEpoch;

                try
                {
                    var (scope, panel) = await Task.Run(() => ScanLinks(note, withPanel, token), token);
                    if (IsClosed) return;
                    if (token.IsCancellationRequested) continue;

                    // Mientras se leía, la nota pudo cambiar de ruta o bloquearse una sesión: lo leído ya no vale.
                    if (epoch != _vaultService.ContentPurgeEpoch || !VaultService.PathsEqual(note.FullPath, Note.FullPath))
                    {
                        _scopeStale = true;
                        _panelStale |= withPanel;
                        continue;
                    }

                    _linkScope = scope;
                    if (panel is not null) Backlinks.Publish(panel);
                    LinkScopeChanged?.Invoke();
                }
                catch (OperationCanceledException)
                {
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Error($"No se pudieron calcular los enlaces de '{Note.FullPath}'", ex);
        }
        finally
        {
            _linksCancellation = null;
            _linksRunning = false;
        }
    }

    private (NoteLinkIndex Scope, EditorLinksSnapshot? Panel) ScanLinks(NoteFile note, bool withPanel,
        CancellationToken token)
    {
        using var span = InteractionTrace.Measure("Editor.Enlaces");
        // Las notas del catálogo, sin copiarlas: así cada pestaña solo añade su índice.
        var scope = new NoteLinkIndex(_vaultService.SnapshotAllNotesAcrossVault(token));
        return (scope, withPanel
            ? EditorBacklinksViewModel.Compute(scope, note, _vaultService.ReadContentForScan, token)
            : null);
    }

    partial void OnActiveSidePanelTabChanged(string value) => PumpLinks();
}
