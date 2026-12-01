using System.Linq;
using enki.Localization;
using enki.Models;
using enki.Services;

namespace enki.ViewModels;

/// <summary>Tarjetas recurrentes (FC-09) en el tablero: la regla vive en <see cref="KanbanService.SpawnNextOccurrence"/>
/// (compartida con el movimiento entre tableros y el asistente); aquí solo se refleja la tarjeta nueva en
/// la columna visible, se deshace si el guardado falla y se avisa al usuario.</summary>
public sealed partial class KanbanViewModel
{
    /// <summary>Crea la siguiente ocurrencia de <paramref name="card"/> si procede y le da su viewmodel en
    /// la columna del tablero actual. No guarda.</summary>
    private KanbanRecurrenceSpawn? SpawnNextOccurrence(KanbanCardViewModel card)
    {
        if (_kanbanService.SpawnNextOccurrence(card.Card) is not { } spawn) return null;
        Columns.FirstOrDefault(c => ReferenceEquals(c.Column, spawn.Column))?.Cards.Add(new KanbanCardViewModel(spawn.Card));
        card.RefreshFromModel();
        return spawn;
    }

    /// <summary>Guarda el tablero; si falla, retira la ocurrencia recién creada para que memoria y disco no
    /// discrepen. Con éxito, la muestra según los filtros activos y la anuncia.</summary>
    private void PersistWithSpawn(KanbanCardViewModel source, KanbanRecurrenceSpawn? spawned)
    {
        try { Persist(); }
        catch
        {
            if (spawned is not null) RollbackSpawn(source, spawned);
            throw;
        }

        if (spawned is not null) AnnounceSpawn(spawned);
    }

    private void RollbackSpawn(KanbanCardViewModel source, KanbanRecurrenceSpawn spawn)
    {
        if (Columns.FirstOrDefault(c => ReferenceEquals(c.Column, spawn.Column)) is { } column
            && column.Cards.FirstOrDefault(c => ReferenceEquals(c.Card, spawn.Card)) is { } added)
            column.Cards.Remove(added);
        KanbanService.UndoSpawn(source.Card, spawn);
        source.RefreshFromModel();
    }

    private void AnnounceSpawn(KanbanRecurrenceSpawn spawn)
    {
        ApplyFilters();
        RefreshTagFilter();
        var due = spawn.Card.DueDateUtc is { } d ? KanbanCard.FormatDueLabel(d) : string.Empty;
        _notificationService?.PushLocalized(
            LocalizedTextFormatter.Format("Kanban_Notify_RecurrenceSpawned_Title"),
            LocalizedTextFormatter.Format("Kanban_Notify_RecurrenceSpawned_Message", spawn.Card.Title, _kanbanService.ColumnLabel(spawn.Column), due),
            NotificationSeverity.Success);
    }
}
