using enki.Services;
using Xunit;

namespace enki.Tests.Services;

public sealed class NoteFrontMatterIntegrityTests
{
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void ChangingTags_PreservesCommentsUnknownKeysBodyIndentAndMixedNewlines(string newline)
    {
        var prefix = "---" + newline + "# conservar ñ" + newline;
        var suffix = "unknown: {uno: 1}" + newline + "---" + newline + "\n  código sangrado\r\nfin\n";
        var result = NoteTagHelper.SetTags(prefix + "tags: [vieja] # comentario" + newline + suffix, ["nueva"]);
        Assert.Equal(prefix + "tags: [nueva] # comentario" + newline + suffix, result);
    }

    [Fact]
    public void TagReading_HandlesQuotesCommentsAndNestedKeys()
    {
        const string input = "---\ntags: [\"a,b\", año] # comentario\nnested:\n  tags: [no]\n---\n";
        Assert.Equal(new[] { "a,b", "año" }, NoteTagHelper.ExtractTags(input));
        Assert.Equal(input, NoteTagHelper.SetTags(input, ["a,b", "año"]));
    }

    [Fact]
    public void TagWriting_QuotesSpecialCharactersAndProtectsYamlAnchors()
    {
        var result = NoteTagHelper.SetTags("# Cuerpo", ["a,b", "c:d"]);
        Assert.Equal(new[] { "a,b", "c:d" }, NoteTagHelper.ExtractTags(result));
        const string anchored = "---\ntags: &shared [vieja]\nunknown: *shared\n---\n";
        Assert.Throws<System.FormatException>(() => NoteTagHelper.SetTags(anchored, ["nueva"]));
    }

    [Fact]
    public void ChangingProperty_PreservesOtherYamlAndExactBody()
    {
        const string input = "---\r\n# inicio\nstatus: viejo # estado\r\nnested:\n  tags: [no tocar]\r\n---\r\n\n  código\r\n";
        Assert.Equal(input.Replace("status: viejo", "status: \"nuevo\""), NotePropertyHelper.Set(input, "status", "nuevo"));
        Assert.Equal(input, NoteTagHelper.SetTags(input, []));
    }

    [Fact]
    public void RemovingListTags_KeepsCommentsAndDoesNotDeleteOtherLists()
    {
        const string input = "---\ntags:\n  - vieja\n  # explicación\n  - otra\nunknown:\n  - mantener\n---\n\n  código";
        Assert.Equal("---\n  # explicación\nunknown:\n  - mantener\n---\n\n  código", NoteTagHelper.SetTags(input, []));
    }
}
