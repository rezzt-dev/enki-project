using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using enki.Models;

namespace enki.Services;

/// <summary>Estado de un elemento fijado al resolverlo contra su entidad real.</summary>
public enum PinnedItemState
{
    Available,
    Locked,
    Missing
}

/// <summary>Un elemento fijado ya resuelto: la referencia guardada más lo necesario para pintarlo. Nunca
/// contiene una copia del contenido, solo el nombre visible y, para las notas, la ruta absoluta.</summary>
public sealed record ResolvedPinnedItem(PinnedItem Item, string Title, string Detail, PinnedItemState State,
    string? NotePath = null, Session? Session = null, KanbanBoard? Board = null, NoteQuery? Query = null,
    SavedSearch? GlobalSearch = null);

/// <summary>Elementos fijados del vault (FC-01): notas, tableros Kanban, sesiones y búsquedas guardadas.
/// Guarda referencias en <see cref="VaultSettings.PinnedItems"/> —mismo archivo y mismo guardado que el resto
/// de ajustes del vault— y las mantiene al día cuando Enki renombra o mueve una nota o una carpeta. Lo que
/// cambie fuera de Enki se trata como referencia débil: se marca como no disponible y se avisa una vez.</summary>
public sealed class PinnedItemsService
{
    /// <summary>Límite de elementos fijados: una lista de accesos con más entradas deja de ser rápida de
    /// recorrer, que es su único propósito.</summary>
    public const int MaximumItems = 30;

    private readonly VaultService _vaultService;
    private readonly VaultSettingsService _vaultSettingsService;

    /// <summary>Se dispara tras cualquier cambio guardado en la lista.</summary>
    public event Action? Changed;

    public PinnedItemsService(VaultService vaultService, VaultSettingsService vaultSettingsService)
    {
        _vaultService = vaultService;
        _vaultSettingsService = vaultSettingsService;
        _vaultService.NoteRelocated += OnNoteRelocated;
        _vaultService.FolderChanged += OnFolderChanged;
    }

    public IReadOnlyList<PinnedItem> Items => _vaultSettingsService.Settings.PinnedItems;

    public bool HasItems => Items.Count > 0;

    public bool IsPinned(PinnedItemKind kind, string target) => Find(kind, target) is not null;

    public bool IsNotePinned(string fullPath) =>
        TryGetNoteTarget(fullPath) is { } target && IsPinned(PinnedItemKind.Note, target);

    /// <summary>Fija o quita el elemento. Devuelve el estado final. Lanza <see cref="InvalidOperationException"/>
    /// si ya se alcanzó <see cref="MaximumItems"/> y las excepciones de E/S del guardado; en ambos casos la
    /// lista en memoria queda como estaba.</summary>
    public bool Toggle(PinnedItemKind kind, string target)
    {
        if (Find(kind, target) is not null)
        {
            Unpin(kind, target);
            return false;
        }
        Pin(kind, target);
        return true;
    }

    public void Pin(PinnedItemKind kind, string target)
    {
        if (string.IsNullOrWhiteSpace(target)) throw new ArgumentException("La referencia no puede estar vacía.", nameof(target));
        if (Find(kind, target) is not null) return;
        if (Items.Count >= MaximumItems) throw new InvalidOperationException("Se alcanzó el máximo de elementos fijados.");
        Mutate(items => items.Add(new PinnedItem { Kind = kind, Target = target }));
    }

    public void Unpin(PinnedItemKind kind, string target)
    {
        if (Find(kind, target) is null) return;
        Mutate(items => items.RemoveAll(item => Matches(item, kind, target)));
    }

    public void ToggleNote(string fullPath) =>
        Toggle(PinnedItemKind.Note, TryGetNoteTarget(fullPath) ?? throw new ArgumentException("La nota no está dentro del vault.", nameof(fullPath)));

    /// <summary>Referencia portable de una nota: su ruta relativa al vault con <c>/</c>. Null si la ruta no
    /// cae dentro del vault abierto.</summary>
    public string? TryGetNoteTarget(string fullPath)
    {
        var root = _vaultService.VaultPath;
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(fullPath)) return null;
        if (!VaultService.IsWithinFolder(fullPath, root) || VaultService.PathsEqual(fullPath, root)) return null;
        return Path.GetRelativePath(root, fullPath).Replace(Path.DirectorySeparatorChar, '/');
    }

    public string ToFullPath(string noteTarget) =>
        Path.GetFullPath(Path.Combine(_vaultService.VaultPath, noteTarget.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>Resuelve cada referencia contra las entidades reales que le pasa el llamante (tableros,
    /// sesiones y búsquedas guardadas ya cargados), sin leer el contenido de ninguna nota.</summary>
    public List<ResolvedPinnedItem> Resolve(IEnumerable<KanbanBoard> boards, IEnumerable<Session> sessions,
        IEnumerable<NoteQuery> queries, Func<Session, bool> isSessionUnlocked, IEnumerable<SavedSearch>? globalSearches = null)
    {
        var searchList = globalSearches?.ToList() ?? [];
        var boardList = boards.ToList();
        var sessionList = sessions.ToList();
        var queryList = queries.ToList();
        var result = new List<ResolvedPinnedItem>(Items.Count);
        foreach (var item in Items)
        {
            result.Add(item.Kind switch
            {
                PinnedItemKind.Note => ResolveNote(item, sessionList),
                PinnedItemKind.KanbanBoard => boardList.FirstOrDefault(b => b.Id == item.Target) is { } board
                    ? new ResolvedPinnedItem(item, board.Name, string.Empty, PinnedItemState.Available, Board: board)
                    : Missing(item),
                PinnedItemKind.Session => sessionList.FirstOrDefault(s => s.Id == item.Target) is { } session
                    ? new ResolvedPinnedItem(item, session.Name, string.Empty,
                        isSessionUnlocked(session) ? PinnedItemState.Available : PinnedItemState.Locked, Session: session)
                    : Missing(item),
                PinnedItemKind.SavedSearch => queryList.FirstOrDefault(q => string.Equals(q.Name, item.Target, StringComparison.OrdinalIgnoreCase)) is { } query
                    ? new ResolvedPinnedItem(item, query.Name, string.Empty, PinnedItemState.Available, Query: query)
                    : Missing(item),
                PinnedItemKind.GlobalSearch => searchList.FirstOrDefault(s => s.Id == item.Target) is { } search
                    ? new ResolvedPinnedItem(item, search.Name, string.Empty, PinnedItemState.Available, GlobalSearch: search)
                    : Missing(item),
                _ => Missing(item)
            });
        }
        return result;
    }

    /// <summary>Marca como avisadas las referencias que siguen sin destino y limpia la marca de las que han
    /// vuelto. Devuelve las que no se habían avisado todavía, para que el llamante avise una sola vez. Solo
    /// guarda si algo cambió.</summary>
    public IReadOnlyList<ResolvedPinnedItem> TakeNewlyMissing(IReadOnlyList<ResolvedPinnedItem> resolved)
    {
        var newlyMissing = resolved.Where(r => r.State == PinnedItemState.Missing && !r.Item.MissingNotified).ToList();
        var recovered = resolved.Where(r => r.State != PinnedItemState.Missing && r.Item.MissingNotified).ToList();
        if (newlyMissing.Count == 0 && recovered.Count == 0) return [];
        var missingKeys = newlyMissing.Select(r => (r.Item.Kind, r.Item.Target)).ToHashSet();
        var recoveredKeys = recovered.Select(r => (r.Item.Kind, r.Item.Target)).ToHashSet();
        try
        {
            Mutate(items =>
            {
                foreach (var item in items)
                {
                    if (missingKeys.Contains((item.Kind, item.Target))) item.MissingNotified = true;
                    else if (recoveredKeys.Contains((item.Kind, item.Target))) item.MissingNotified = false;
                }
            }, notify: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException)
        {
            // Sin poder guardar la marca, el aviso se repetirá la próxima vez: es preferible a no avisar.
            LogService.Warning("No se pudo guardar el estado de los elementos fijados", ex);
        }
        return newlyMissing;
    }

    private ResolvedPinnedItem ResolveNote(PinnedItem item, IReadOnlyList<Session> sessions)
    {
        var path = ToFullPath(item.Target);
        var title = Path.GetFileNameWithoutExtension(path);
        if (!VaultService.IsWithinFolder(path, _vaultService.VaultPath) || !File.Exists(path))
            return new ResolvedPinnedItem(item, title, Folder(item.Target), PinnedItemState.Missing, NotePath: path);
        var session = sessions.FirstOrDefault(s => VaultService.IsWithinFolder(path, s.RootPath));
        var detail = session is null ? Folder(item.Target) : session.Name;
        var state = _vaultService.IsPathInLockedSession(path) ? PinnedItemState.Locked : PinnedItemState.Available;
        return new ResolvedPinnedItem(item, title, detail, state, NotePath: path, Session: session);
    }

    private static string Folder(string target)
    {
        var slash = target.LastIndexOf('/');
        return slash <= 0 ? string.Empty : target[..slash];
    }

    private static ResolvedPinnedItem Missing(PinnedItem item) =>
        new(item, item.Target, string.Empty, PinnedItemState.Missing);

    private PinnedItem? Find(PinnedItemKind kind, string target) =>
        Items.FirstOrDefault(item => Matches(item, kind, target));

    private static bool Matches(PinnedItem item, PinnedItemKind kind, string target) =>
        item.Kind == kind && string.Equals(item.Target, target, kind switch
        {
            PinnedItemKind.Note => VaultService.PathComparison,
            PinnedItemKind.SavedSearch => StringComparison.OrdinalIgnoreCase,
            _ => StringComparison.Ordinal
        });

    /// <summary>Aplica el cambio sobre una copia y solo la publica si el guardado tiene éxito.</summary>
    private void Mutate(Action<List<PinnedItem>> change, bool notify = true)
    {
        var settings = _vaultSettingsService.Settings;
        var previous = settings.PinnedItems;
        var next = previous.Select(item => item.Clone()).ToList();
        change(next);
        settings.PinnedItems = next;
        try
        {
            _vaultSettingsService.Save();
        }
        catch
        {
            settings.PinnedItems = previous;
            throw;
        }
        if (notify) Changed?.Invoke();
    }

    /// <summary>Traslada las referencias a una nota renombrada o movida. Un fallo al guardar no debe deshacer
    /// el renombrado, que ya se ha hecho: se registra y la referencia queda como no disponible.</summary>
    private void OnNoteRelocated(string oldPath, string newPath)
    {
        if (TryGetNoteTarget(oldPath) is not { } oldTarget || !IsPinned(PinnedItemKind.Note, oldTarget)) return;
        var newTarget = TryGetNoteTarget(newPath);
        TryMutate(items =>
        {
            foreach (var item in items.Where(i => Matches(i, PinnedItemKind.Note, oldTarget)))
            {
                if (newTarget is null) continue;
                item.Target = newTarget;
                item.MissingNotified = false;
            }
        });
    }

    private void OnFolderChanged(FolderMutation change)
    {
        if (change.DestinationPath is not { } destination || VaultService.PathsEqual(change.SourcePath, destination)) return;
        if (TryGetNoteTarget(change.SourcePath) is not { } oldPrefix || TryGetNoteTarget(destination) is not { } newPrefix) return;
        var comparison = VaultService.PathComparison;
        var affected = Items.Any(item => item.Kind == PinnedItemKind.Note && item.Target.StartsWith(oldPrefix + "/", comparison));
        if (!affected) return;
        TryMutate(items =>
        {
            foreach (var item in items.Where(i => i.Kind == PinnedItemKind.Note && i.Target.StartsWith(oldPrefix + "/", comparison)))
            {
                item.Target = newPrefix + item.Target[oldPrefix.Length..];
                item.MissingNotified = false;
            }
        });
    }

    private void TryMutate(Action<List<PinnedItem>> change)
    {
        try { Mutate(change); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException)
        {
            LogService.Warning("No se pudieron actualizar los elementos fijados tras mover una nota", ex);
        }
    }
}
