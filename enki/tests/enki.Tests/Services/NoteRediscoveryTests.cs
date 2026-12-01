using System;
using System.Collections.Generic;
using System.Linq;
using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>FC-02: selección de «un día como hoy» y de la nota al azar, sobre notas en memoria.</summary>
public class NoteRediscoveryTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    private static NoteFile Note(string name, DateTime? modified = null, Dictionary<string, string>? properties = null,
        params string[] tags) => new()
    {
        FullPath = "/vault/" + name + ".md",
        Title = name,
        ModifiedUtc = (modified ?? new DateTime(2026, 11, 20, 12, 0, 0)).ToUniversalTime(),
        Tags = [..tags],
        Properties = new Dictionary<string, string>(properties ?? [], StringComparer.OrdinalIgnoreCase)
    };

    [Fact]
    public void CreationDate_PrefersDailyNoteName_ThenProperty()
    {
        Assert.Equal(new DateOnly(2023, 12, 1), NoteRediscovery.CreationDate(Note("2023-12-01")));
        Assert.Equal(new DateOnly(2021, 5, 4), NoteRediscovery.CreationDate(
            Note("Idea", properties: new() { ["created"] = "2021-05-04T10:30" })));
        Assert.Equal(new DateOnly(2020, 1, 2), NoteRediscovery.CreationDate(
            Note("Otra", properties: new() { ["fecha"] = "\"2020-01-02\"" })));
        Assert.Null(NoteRediscovery.CreationDate(Note("Sin fecha", properties: new() { ["created"] = "ayer" })));
    }

    [Fact]
    public void OnThisDay_MatchesCreationAndEditionOfPastYearsOnly()
    {
        var notes = new[]
        {
            Note("2024-12-01"),
            Note("Editada", modified: new DateTime(2022, 12, 1, 18, 0, 0)),
            Note("Hoy mismo", modified: new DateTime(2026, 12, 1, 9, 0, 0)),
            Note("Otro día", modified: new DateTime(2023, 11, 30, 9, 0, 0)),
            Note("Con propiedad", properties: new() { ["created"] = "2019-12-01" })
        };

        var matches = NoteRediscovery.OnThisDay(notes, Today, max: 10);

        Assert.Equal(["Con propiedad", "Editada", "2024-12-01"], matches.Select(m => m.Note.Title));
        Assert.Equal([7, 4, 2], matches.Select(m => m.YearsAgo));
        Assert.Equal([true, false, true], matches.Select(m => m.IsCreation));
    }

    [Fact]
    public void OnThisDay_RespectsMax()
    {
        var notes = Enumerable.Range(2010, 10).Select(y => Note($"{y}-12-01"));

        Assert.Equal(3, NoteRediscovery.OnThisDay(notes, Today, max: 3).Count);
    }

    [Fact]
    public void IsSameDay_ShowsLeapDayOnFebruary28OfCommonYears()
    {
        Assert.True(NoteRediscovery.IsSameDay(new DateOnly(2024, 2, 29), new DateOnly(2027, 2, 28)));
        Assert.False(NoteRediscovery.IsSameDay(new DateOnly(2024, 2, 29), new DateOnly(2028, 2, 28)));
        Assert.True(NoteRediscovery.IsSameDay(new DateOnly(2024, 2, 29), new DateOnly(2028, 2, 29)));
        Assert.False(NoteRediscovery.IsSameDay(new DateOnly(2026, 12, 1), Today));
    }

    [Fact]
    public void ApplyFilter_ByTagAndAge()
    {
        var notes = new[]
        {
            Note("Reciente", modified: new DateTime(2026, 11, 28), tags: "ideas"),
            Note("Antigua", modified: new DateTime(2025, 1, 10), tags: "Ideas"),
            Note("Antigua sin etiqueta", modified: new DateTime(2024, 1, 10))
        };

        Assert.Equal(["Reciente", "Antigua"], NoteRediscovery.ApplyFilter(notes, new RediscoveryFilter("#ideas", 0), Today).Select(n => n.Title));
        Assert.Equal(["Antigua", "Antigua sin etiqueta"], NoteRediscovery.ApplyFilter(notes, new RediscoveryFilter("", 90), Today).Select(n => n.Title));
        Assert.Equal(["Antigua"], NoteRediscovery.ApplyFilter(notes, new RediscoveryFilter("ideas", 365), Today).Select(n => n.Title));
    }

    [Fact]
    public void PickRandom_IsStableForSameSeedRegardlessOfOrder()
    {
        var notes = Enumerable.Range(0, 20).Select(i => Note("n" + i)).ToList();
        var seed = NoteRediscovery.DailySeed(Today, 0);

        var first = NoteRediscovery.PickRandom(notes, seed);
        var shuffled = NoteRediscovery.PickRandom(Enumerable.Reverse(notes), seed);

        Assert.Same(first, shuffled);
        Assert.Null(NoteRediscovery.PickRandom([], seed));
        Assert.NotEqual(NoteRediscovery.DailySeed(Today, 0), NoteRediscovery.DailySeed(Today, 1));
        Assert.NotEqual(NoteRediscovery.DailySeed(Today, 0), NoteRediscovery.DailySeed(Today.AddDays(1), 0));
    }
}
