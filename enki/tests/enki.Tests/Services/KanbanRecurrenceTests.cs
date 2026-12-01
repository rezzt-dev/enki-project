using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>Regla «al completar, crear la siguiente» de las tarjetas recurrentes (FC-09).</summary>
public class KanbanRecurrenceTests : IDisposable
{
    private readonly string _storageDirectory =
        Path.Combine(Path.GetTempPath(), "enki-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_storageDirectory)) Directory.Delete(_storageDirectory, recursive: true);
    }

    private static KanbanCard Card(PolarRecurrence recurrence, DateTime? dueUtc) => new()
    {
        Id = "c1",
        Title = "Regar plantas",
        Description = "Todas",
        Priority = KanbanPriority.High,
        DueDateUtc = dueUtc,
        Recurrence = recurrence,
        Tags = ["casa"],
        Links = ["https://example.com"],
        Blocks = ["otra"],
        CompletedAtUtc = DateTime.UtcNow,
        Subtasks =
        [
            new KanbanSubtask { Id = "s1", Title = "Salón", IsDone = true },
            new KanbanSubtask { Id = "s2", Title = "Terraza", IsDone = true }
        ]
    };

    [Fact]
    public void CreateNextOccurrence_Daily_CopiesContentAndResetsSubtasks()
    {
        var now = new DateTime(2026, 3, 10, 8, 0, 0, DateTimeKind.Utc);
        var card = Card(PolarRecurrence.Daily, new DateTime(2026, 3, 10, 9, 0, 0, DateTimeKind.Utc));

        var next = KanbanRecurrence.CreateNextOccurrence(card, now, TimeZoneInfo.Utc);

        Assert.NotNull(next);
        Assert.NotEqual(card.Id, next!.Id);
        Assert.Equal(new DateTime(2026, 3, 11, 9, 0, 0, DateTimeKind.Utc), next.DueDateUtc);
        Assert.Equal(card.Title, next.Title);
        Assert.Equal(card.Description, next.Description);
        Assert.Equal(card.Priority, next.Priority);
        Assert.Equal(card.Tags, next.Tags);
        Assert.Equal(card.Links, next.Links);
        Assert.Equal(PolarRecurrence.Daily, next.Recurrence);
        Assert.Empty(next.Blocks);
        Assert.Null(next.CompletedAtUtc);
        Assert.Null(next.NextOccurrenceId);
        Assert.Equal(["Salón", "Terraza"], next.Subtasks.Select(s => s.Title));
        Assert.All(next.Subtasks, s => Assert.False(s.IsDone));
        Assert.DoesNotContain(next.Subtasks, s => s.Id is "s1" or "s2");
        Assert.Equal(next.Id, card.NextOccurrenceId);
        // Las listas no se comparten: editar la nueva no toca a la completada.
        next.Tags.Add("x");
        Assert.Single(card.Tags);
    }

    [Fact]
    public void CreateNextOccurrence_CompletedLate_SkipsToFirstFutureDate()
    {
        var due = new DateTime(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc);
        var now = new DateTime(2026, 3, 10, 12, 0, 0, DateTimeKind.Utc);
        var next = KanbanRecurrence.CreateNextOccurrence(Card(PolarRecurrence.Daily, due), now, TimeZoneInfo.Utc);

        Assert.Equal(new DateTime(2026, 3, 11, 9, 0, 0, DateTimeKind.Utc), next!.DueDateUtc);
    }

    [Fact]
    public void CreateNextOccurrence_CompletedEarly_AdvancesFromDueDate()
    {
        var due = new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc);
        var now = new DateTime(2026, 3, 10, 12, 0, 0, DateTimeKind.Utc);
        var next = KanbanRecurrence.CreateNextOccurrence(Card(PolarRecurrence.Weekly, due), now, TimeZoneInfo.Utc);

        Assert.Equal(new DateTime(2026, 3, 27, 0, 0, 0, DateTimeKind.Utc), next!.DueDateUtc);
    }

    [Fact]
    public void CreateNextOccurrence_ShiftsStartDateKeepingInterval()
    {
        var card = Card(PolarRecurrence.Monthly, new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc));
        card.StartDateUtc = new DateTime(2026, 1, 12, 0, 0, 0, DateTimeKind.Utc);

        var next = KanbanRecurrence.CreateNextOccurrence(card, new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc), TimeZoneInfo.Utc);

        Assert.Equal(new DateTime(2026, 2, 15, 0, 0, 0, DateTimeKind.Utc), next!.DueDateUtc);
        Assert.Equal(new DateTime(2026, 2, 12, 0, 0, 0, DateTimeKind.Utc), next.StartDateUtc);
    }

    [Fact]
    public void CreateNextOccurrence_Yearly_AddsOneYear()
    {
        var due = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var next = KanbanRecurrence.CreateNextOccurrence(Card(PolarRecurrence.Yearly, due), due, TimeZoneInfo.Utc);

        Assert.Equal(new DateTime(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc), next!.DueDateUtc);
    }

    [Fact]
    public void CalculateNextDueDate_YearlyFromLeapDay_FallsBackToFebruary28()
    {
        var next = PolarTaskService.CalculateNextDueDate(new DateTime(2028, 2, 29, 9, 0, 0, DateTimeKind.Utc), PolarRecurrence.Yearly, TimeZoneInfo.Utc);
        Assert.Equal(new DateTime(2029, 2, 28, 9, 0, 0, DateTimeKind.Utc), next);
    }

    [Theory]
    [InlineData(PolarRecurrence.None, true)]
    [InlineData(PolarRecurrence.Daily, false)]
    public void CreateNextOccurrence_WithoutRecurrenceOrDueDate_ReturnsNull(PolarRecurrence recurrence, bool hasDue)
    {
        var card = Card(recurrence, hasDue ? DateTime.UtcNow : null);
        Assert.Null(KanbanRecurrence.CreateNextOccurrence(card, DateTime.UtcNow));
        Assert.Null(card.NextOccurrenceId);
    }

    [Fact]
    public void CreateNextOccurrence_AlreadySpawned_DoesNotDuplicate()
    {
        var card = Card(PolarRecurrence.Daily, DateTime.UtcNow);
        Assert.NotNull(KanbanRecurrence.CreateNextOccurrence(card, DateTime.UtcNow));
        Assert.Null(KanbanRecurrence.CreateNextOccurrence(card, DateTime.UtcNow));
    }

    [Fact]
    public void CreateNextOccurrence_CorruptRecurrence_ReturnsNull()
    {
        var card = Card((PolarRecurrence)99, DateTime.UtcNow);
        Assert.Null(KanbanRecurrence.CreateNextOccurrence(card, DateTime.UtcNow));
    }

    [Fact]
    public void MoveCardToBoard_IntoDone_SpawnsInBacklogOfSameBoard()
    {
        var service = new KanbanService(_storageDirectory);
        var board = service.DefaultBoard;
        var backlog = board.Columns.First(c => c.Role == CoreColumnRole.Backlog);
        var done = board.Columns.First(c => c.Role == CoreColumnRole.Done);
        var card = Card(PolarRecurrence.Daily, DateTime.UtcNow.AddHours(1));
        card.CompletedAtUtc = null;
        backlog.Cards.Add(card);
        service.Save();

        service.MoveCardToBoard(card.Id, board.Id, done.Id);

        Assert.NotNull(card.NextOccurrenceId);
        var spawned = Assert.Single(backlog.Cards, c => c.Id == card.NextOccurrenceId);
        Assert.Null(spawned.CompletedAtUtc);

        var reloaded = new KanbanService(_storageDirectory);
        var reloadedCard = reloaded.FindCardLocation(card.Id)!.Card;
        Assert.Equal(PolarRecurrence.Daily, reloadedCard.Recurrence);
        Assert.Equal(card.NextOccurrenceId, reloadedCard.NextOccurrenceId);
        Assert.NotNull(reloaded.FindCardLocation(spawned.Id));
    }

    [Fact]
    public void Load_LegacyBoardWithoutRecurrence_ReadsNone()
    {
        var service = new KanbanService(_storageDirectory);
        var card = new KanbanCard { Id = "legacy", Title = "Antigua", DueDateUtc = DateTime.UtcNow };
        service.DefaultBoard.Columns[0].Cards.Add(card);
        service.Save();
        var path = Path.Combine(_storageDirectory, "kanban.json");
        // Simula un kanban.json de una versión anterior: las tarjetas no traen los campos nuevos.
        var root = JsonNode.Parse(File.ReadAllText(path))!;
        foreach (var column in root["Boards"]![0]!["Columns"]!.AsArray())
        foreach (var node in column!["Cards"]!.AsArray())
        {
            node!.AsObject().Remove("Recurrence");
            node.AsObject().Remove("NextOccurrenceId");
        }
        File.WriteAllText(path, root.ToJsonString());
        Assert.DoesNotContain("\"Recurrence\"", File.ReadAllText(path));

        var reloaded = new KanbanService(_storageDirectory);

        Assert.False(reloaded.LoadedFromCorruptData);
        Assert.Equal(PolarRecurrence.None, reloaded.FindCardLocation("legacy")!.Card.Recurrence);
    }
}
