using System.IO;
using System.Text;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

public sealed class SvgSafetyTests
{
    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<foreignObject><p>texto</p></foreignObject>")]
    [InlineData("<image href='https://example.com/pixel.png'/>")]
    [InlineData("<image href='file:///etc/passwd'/>")]
    [InlineData("<rect onload='alert(1)'/>")]
    [InlineData("<style>@import 'https://example.com/a.css';</style>")]
    [InlineData("<rect fill='url(https://example.com/a.svg)'/>")]
    [InlineData("<style>rect{fill:u/**/rl(https://example.com/a.svg)}</style>")]
    public void ActiveOrExternalContent_IsRejected(string content)
    {
        Assert.Throws<InvalidDataException>(() => SvgSafety.Validate(Encoding.UTF8.GetBytes($"<svg xmlns='http://www.w3.org/2000/svg'>{content}</svg>")));
    }

    [Fact]
    public void Dtd_IsRejectedBeforeResolvingEntities()
    {
        Assert.Throws<InvalidDataException>(() => SvgSafety.Validate(Encoding.UTF8.GetBytes("<!DOCTYPE svg SYSTEM 'https://example.com/evil.dtd'><svg/>")));
    }

    [Fact]
    public void LocalGradientsAndGeometry_ArePreserved()
    {
        var safe = SvgSafety.Validate(Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg' width='20' height='20'><defs><linearGradient id='g'/></defs><rect width='20' height='20' fill='url(#g)'/></svg>"));
        Assert.Contains("url(#g)", Encoding.UTF8.GetString(safe));
    }
}
