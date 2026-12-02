using System;
using System.Text.RegularExpressions;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

public sealed class NoteTextSearchTests
{
    [Fact]
    public void WholeWord_HandlesUnicodeAndCombiningMarks()
    {
        var result = NoteTextSearch.FindAll("año AÑO años _año año2 caño año\u0301 año", "año", new(WholeWord: true));
        Assert.Equal(3, result.Matches.Count);
        Assert.Equal(0, NoteTextSearch.NextIndex(result.Matches, int.MaxValue));
        Assert.Equal(2, NoteTextSearch.PreviousIndex(result.Matches, 0));
        Assert.Single(NoteTextSearch.FindAll("año AÑO", "año", new(MatchCase: true)).Matches);
    }

    [Fact]
    public void RegexReplacement_UsesCaptureGroupsAndLiteralReplacementKeepsDollars()
    {
        const string text = "nota-12 nota-35";
        var regex = NoteTextSearch.BuildPattern(@"nota-(\d+)", new(UseRegex: true), out _)!;
        var plan = NoteTextSearch.PlanReplaceAll(text, regex, "número $1", true, out var error)!;
        Assert.Equal(TextSearchError.None, error);
        Assert.Equal("número 12 número 35", NoteTextSearch.Apply(text, plan));
        Assert.Equal("$1 $1", NoteTextSearch.Apply(text,
            NoteTextSearch.PlanReplaceAll(text, regex, "$1", false, out _)!));
        Assert.Null(NoteTextSearch.ReplacementForSelection(text, 0, 4, regex, "x", true));
    }

    [Fact]
    public void InvalidRegexAndTimeout_ReturnNoPartialMatches()
    {
        Assert.Equal(TextSearchError.InvalidPattern, NoteTextSearch.FindAll("texto", "[", new(UseRegex: true)).Error);
        var regex = new Regex("(a+)+$", RegexOptions.None, TimeSpan.FromMilliseconds(1));
        var result = NoteTextSearch.FindAll(new string('a', 100_000) + "!", regex);
        Assert.Equal(TextSearchError.Timeout, result.Error);
        Assert.Empty(result.Matches);
        Assert.Null(NoteTextSearch.PlanReplaceAll(new string('a', 100_000) + "!", regex, "x", true, out var error));
        Assert.Equal(TextSearchError.Timeout, error);
    }

    [Fact]
    public void TruncatedAndZeroLengthMatches_DoNotAllowPartialReplacement()
    {
        var text = new string('x', NoteTextSearch.MaxMatches + 1);
        var result = NoteTextSearch.FindAll(text, "x", default);
        Assert.True(result.Truncated);
        Assert.Equal(NoteTextSearch.MaxMatches, result.Matches.Count);
        Assert.Null(NoteTextSearch.PlanReplaceAll(text, new Regex("x"), "", false, out _));
        Assert.Empty(NoteTextSearch.FindAll("a\nb", "^", new(UseRegex: true)).Matches);
        Assert.Equal(-1, NoteTextSearch.PreviousIndex([], 0));
    }
}
