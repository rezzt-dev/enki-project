using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

public class InterfaceDesignServiceTests
{
    [Theory]
    [InlineData(null, InterfaceDesign.Default)]
    [InlineData("", InterfaceDesign.Default)]
    [InlineData("Default", InterfaceDesign.Default)]
    [InlineData("Enhanced", InterfaceDesign.Enhanced)]
    [InlineData("enhanced", InterfaceDesign.Enhanced)]
    [InlineData("Modern", InterfaceDesign.Default)]
    [InlineData("42", InterfaceDesign.Default)]
    public void Parse_FallsBackToDefaultForAnythingUnknown(string? stored, InterfaceDesign expected) =>
        Assert.Equal(expected, InterfaceDesignService.Parse(stored));

    [Fact]
    public void NewSettings_UseTheDefaultDesign() =>
        Assert.Equal(InterfaceDesign.Default, InterfaceDesignService.Parse(new AppSettings().InterfaceDesign));
}
