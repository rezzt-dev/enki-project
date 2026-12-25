using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using enki.Services;
using SkiaSharp;
using Xunit;

namespace enki.Tests.Services;

public sealed class TaskbarIconServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "enki-tests-" + Guid.NewGuid().ToString("N"));

    public TaskbarIconServiceTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string WriteImage(int width, int height)
    {
        var path = Path.Combine(_directory, "origen.png");
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Red);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    [Fact]
    public void Import_ActivatesASquareIconThatSurvivesARestart()
    {
        var service = new TaskbarIconService(new SettingsService(_directory));
        var changes = 0;
        service.IconChanged += () => changes++;

        Assert.True(service.Import(WriteImage(800, 400)).Success);
        Assert.Equal(1, changes);

        using var icon = SKBitmap.Decode(new TaskbarIconService(new SettingsService(_directory)).RenderActive());
        Assert.Equal((256, 256), (icon.Width, icon.Height));
        Assert.Equal(SKColors.Red, icon.GetPixel(128, 128));
        Assert.Equal(0, icon.GetPixel(128, 10).Alpha);
    }

    [Fact]
    public void Disabling_KeepsTheImage_AndRemovingDeletesIt()
    {
        var service = new TaskbarIconService(new SettingsService(_directory));
        service.Import(WriteImage(64, 64));

        service.SetEnabled(false);
        Assert.Null(service.RenderActive());
        Assert.True(service.HasImage);

        service.SetEnabled(true);
        Assert.NotNull(service.RenderActive());

        Assert.True(service.Remove());
        Assert.False(service.HasImage);
        Assert.False(new SettingsService(_directory).Settings.UseCustomTaskbarIcon);
    }

    [Fact]
    public void RenderIco_DrawsEverySizeWindowsAsksFor()
    {
        var ico = TaskbarIconService.RenderIco(File.ReadAllBytes(WriteImage(800, 400)))!;

        Assert.Equal([0, 0, 1, 0], ico[..4]);
        var sides = new List<int>();
        for (var i = 0; i < BitConverter.ToUInt16(ico, 4); i++)
        {
            var entry = 6 + 16 * i;
            var side = ico[entry] == 0 ? 256 : ico[entry];
            var length = BitConverter.ToInt32(ico, entry + 8);
            var offset = BitConverter.ToInt32(ico, entry + 12);
            using var image = SKBitmap.Decode(ico[offset..(offset + length)]);
            Assert.Equal((side, side), (image.Width, image.Height));
            Assert.Equal(SKColors.Red, image.GetPixel(side / 2, side / 2));
            Assert.Equal(0, image.GetPixel(side / 2, 0).Alpha);
            sides.Add(side);
        }
        Assert.Superset(new HashSet<int> { 16, 24, 32, 48, 256 }, sides.ToHashSet());
        Assert.Null(TaskbarIconService.RenderIco([1, 2, 3]));
    }

    [Fact]
    public void InvalidImage_KeepsThePreviousIcon()
    {
        var service = new TaskbarIconService(new SettingsService(_directory));
        service.Import(WriteImage(64, 64));
        var broken = Path.Combine(_directory, "rota.png");
        File.WriteAllText(broken, "no es una imagen");

        Assert.Equal(BrandLogoImportFailure.UnsupportedFormat, service.Import(broken).Failure);
        Assert.NotNull(service.RenderActive());
    }
}
