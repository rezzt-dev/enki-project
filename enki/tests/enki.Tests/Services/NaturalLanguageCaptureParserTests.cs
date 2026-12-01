using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>Pruebas tabulares del intérprete de la captura rápida (FC-03). El instante de referencia es
/// fijo —martes 1 de diciembre de 2026 a las 08:00— para que ningún caso dependa del reloj.</summary>
public class NaturalLanguageCaptureParserTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Local);
    private static readonly CultureInfo Spain = new("es-ES");
    private static readonly CultureInfo UnitedStates = new("en-US");

    [Fact]
    public void Parse_FullSpanishExample_ExtractsEverythingAndCleansTitle()
    {
        var result = NaturalLanguageCaptureParser.Parse("llamar al dentista mañana 10h !alta #salud", Now, Spain);

        Assert.Equal("llamar al dentista", result.Title);
        Assert.Equal(new DateOnly(2026, 12, 2), result.Date);
        Assert.Equal(new TimeOnly(10, 0), result.Time);
        Assert.Equal(KanbanPriority.High, result.Priority);
        Assert.Equal(["salud"], result.Tags);
        Assert.Equal(4, result.Tokens.Count);
    }

    [Fact]
    public void Parse_FullEnglishExample_ExtractsEverything()
    {
        var result = NaturalLanguageCaptureParser.Parse("Call the dentist tomorrow at 5pm !low #health", Now, UnitedStates);

        Assert.Equal("Call the dentist", result.Title);
        Assert.Equal(new DateOnly(2026, 12, 2), result.Date);
        Assert.Equal(new TimeOnly(17, 0), result.Time);
        Assert.Equal(KanbanPriority.Low, result.Priority);
        Assert.Equal(["health"], result.Tags);
    }

    public static IEnumerable<object[]> DateCases() =>
    [
        ["revisar informe hoy", "2026-12-01", "revisar informe"],
        ["revisar informe pasado mañana", "2026-12-03", "revisar informe"],
        ["revisar informe en 3 días", "2026-12-04", "revisar informe"],
        ["revisar informe dentro de dos semanas", "2026-12-15", "revisar informe"],
        ["revisar informe el viernes", "2026-12-04", "revisar informe"],
        ["revisar informe para el martes", "2026-12-08", "revisar informe"],
        ["revisar informe este martes", "2026-12-01", "revisar informe"],
        ["revisar informe la semana que viene", "2026-12-07", "revisar informe"],
        ["revisar informe el 15 de marzo", "2027-03-15", "revisar informe"],
        ["revisar informe 20 de diciembre", "2026-12-20", "revisar informe"],
        ["revisar informe 15/03", "2027-03-15", "revisar informe"],
        ["revisar informe 2026-12-24", "2026-12-24", "revisar informe"],
        ["review report next week", "2026-12-07", "review report"],
        ["review report on friday", "2026-12-04", "review report"],
        ["review report in 2 weeks", "2026-12-15", "review report"],
        ["review report march 15", "2027-03-15", "review report"],
        ["review report Dec 24, 2026", "2026-12-24", "review report"]
    ];

    [Theory]
    [MemberData(nameof(DateCases))]
    public void Parse_RecognizesDates(string text, string expectedDate, string expectedTitle)
    {
        var result = NaturalLanguageCaptureParser.Parse(text, Now, Spain);

        Assert.Equal(DateOnly.ParseExact(expectedDate, "yyyy-MM-dd", CultureInfo.InvariantCulture), result.Date);
        Assert.Equal(expectedTitle, result.Title);
    }

    [Theory]
    [InlineData("comprar pan a las 10", 10, 0)]
    [InlineData("comprar pan a las 7 de la tarde", 19, 0)]
    [InlineData("comprar pan 17h30", 17, 30)]
    [InlineData("comprar pan 9:45", 9, 45)]
    [InlineData("buy bread at 10:15am", 10, 15)]
    [InlineData("buy bread 12pm", 12, 0)]
    [InlineData("buy bread at noon", 12, 0)]
    public void Parse_RecognizesTimes(string text, int hour, int minute)
    {
        var result = NaturalLanguageCaptureParser.Parse(text, Now, Spain);

        Assert.Equal(new TimeOnly(hour, minute), result.Time);
        Assert.Contains(result.Title, new[] { "comprar pan", "buy bread" });
        Assert.DoesNotContain(result.Tokens, t => t.Kind == CaptureTokenKind.Date);
    }

    [Fact]
    public void Parse_TimeOnly_UsesTodayWhenStillAhead_AndTomorrowWhenPast()
    {
        Assert.Equal(new DateOnly(2026, 12, 1), NaturalLanguageCaptureParser.Parse("tarea 10h", Now, Spain).Date);
        Assert.Equal(new DateOnly(2026, 12, 2), NaturalLanguageCaptureParser.Parse("tarea 7h", Now, Spain).Date);
    }

    [Fact]
    public void Parse_NumericDate_FollowsCultureOrder()
    {
        Assert.Equal(new DateOnly(2027, 4, 3), NaturalLanguageCaptureParser.Parse("x 03/04", Now, Spain).Date);
        Assert.Equal(new DateOnly(2027, 3, 4), NaturalLanguageCaptureParser.Parse("x 03/04", Now, UnitedStates).Date);
    }

    [Theory]
    [InlineData("trabajar por la mañana")]
    [InlineData("leer el capítulo 1-2")]
    [InlineData("may I help")]
    [InlineData("march forward")]
    [InlineData("aprender C# y F#")]
    [InlineData("pasos 10.30 del manual")]
    public void Parse_DoesNotInventDetailsFromOrdinaryWords(string text)
    {
        var result = NaturalLanguageCaptureParser.Parse(text, Now, Spain);

        Assert.False(result.HasDetails);
        Assert.Equal(text, result.Title);
    }

    [Fact]
    public void Parse_IgnoredKeys_KeepTextInTitleAndSkipValue()
    {
        var ignored = new HashSet<string> { "date", "tag:salud" };

        var result = NaturalLanguageCaptureParser.Parse("dentista mañana 10h #salud", Now, Spain, ignored);

        Assert.Equal("dentista mañana #salud", result.Title);
        Assert.Equal(new TimeOnly(10, 0), result.Time);
        Assert.Empty(result.Tags);
        Assert.Equal(3, result.Tokens.Count);
    }

    [Fact]
    public void Parse_OnlyFirstLineIsInterpreted()
    {
        var result = NaturalLanguageCaptureParser.Parse("idea suelta\nmañana #otra", Now, Spain);

        Assert.Equal("idea suelta", result.Title);
        Assert.False(result.HasDetails);
    }

    [Fact]
    public void Parse_OnlyDetails_FallsBackToRawLineAsTitle()
    {
        var result = NaturalLanguageCaptureParser.Parse("mañana 10h", Now, Spain);

        Assert.Equal("mañana 10h", result.Title);
        Assert.Equal(new DateOnly(2026, 12, 2), result.Date);
    }

    [Fact]
    public void Parse_FebruaryThirtieth_IsRejected()
    {
        var result = NaturalLanguageCaptureParser.Parse("x 30 de febrero", Now, Spain);

        Assert.Null(result.Date);
    }

    [Fact]
    public void Parse_PriorityAliases()
    {
        Assert.Equal(KanbanPriority.High, NaturalLanguageCaptureParser.Parse("x !1", Now, Spain).Priority);
        Assert.Equal(KanbanPriority.Medium, NaturalLanguageCaptureParser.Parse("x !media", Now, Spain).Priority);
        Assert.Equal(KanbanPriority.Low, NaturalLanguageCaptureParser.Parse("x !baja", Now, Spain).Priority);
        Assert.Null(NaturalLanguageCaptureParser.Parse("¡hola!alta", Now, Spain).Priority);
    }

    [Fact]
    public void Parse_DuplicatedTags_AreReportedOnce()
    {
        var result = NaturalLanguageCaptureParser.Parse("x #Salud #salud", Now, Spain);

        Assert.Equal(["Salud"], result.Tags);
        Assert.Single(result.Tokens, t => t.Kind == CaptureTokenKind.Tag);
    }

    [Fact]
    public void DueLocal_CombinesDateAndTime()
    {
        var result = NaturalLanguageCaptureParser.Parse("x mañana 10:30", Now, Spain);

        Assert.Equal(new DateTime(2026, 12, 2, 10, 30, 0), result.DueLocal);
        Assert.Equal(new DateTime(2026, 12, 2), NaturalLanguageCaptureParser.Parse("x mañana", Now, Spain).DueLocal);
        Assert.Null(NaturalLanguageCaptureParser.Parse("x", Now, Spain).DueLocal);
    }

    [Fact]
    public void Parse_OnlyRequestedKinds_LeavesTheRestInTheTitle()
    {
        var result = NaturalLanguageCaptureParser.Parse("dentista mañana 10h !alta #salud", Now, Spain,
            kinds: CaptureParseKinds.Priority | CaptureParseKinds.Tags);

        Assert.Equal("dentista mañana 10h", result.Title);
        Assert.Null(result.Date);
        Assert.Null(result.Time);
        Assert.Equal(KanbanPriority.High, result.Priority);
        Assert.Equal(["salud"], result.Tags);
        Assert.DoesNotContain(result.Tokens, t => t.Kind is CaptureTokenKind.Date or CaptureTokenKind.Time);
    }

    [Fact]
    public void Parse_NoKinds_ReturnsTheFirstLineUntouched()
    {
        var result = NaturalLanguageCaptureParser.Parse("dentista mañana !alta #salud\nnotas", Now, Spain,
            kinds: CaptureParseKinds.None);

        Assert.Equal("dentista mañana !alta #salud", result.Title);
        Assert.False(result.HasDetails);
        Assert.Empty(result.Tokens);
    }
}
