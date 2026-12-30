using System;
using System.IO;
using SkiaSharp;

namespace enki.Services;

/// <summary>
/// Ajustes › Apariencia › Icono de la barra de tareas y la bandeja: la imagen con la que el sistema representa
/// a Enki mientras está abierto. Guarda el archivo elegido con las mismas reglas que el logo del sidebar
/// (<see cref="BrandLogoService"/>), pero siempre en la carpeta global y no en la del vault: el icono es de
/// este equipo, hace falta antes de abrir ningún vault y no debe viajar con uno sincronizado.
/// </summary>
public sealed class TaskbarIconService
{
    /// <summary>Lado del icono que se entrega al sistema, el mayor que usan los escritorios habituales.</summary>
    public const int IconPixels = 256;

    /// <summary>Lados del .ico de Windows: 16 (bandeja) y 24/32 (barra de tareas) a las escalas habituales.</summary>
    private static readonly int[] WindowsIconSizes = [16, 20, 24, 30, 32, 36, 40, 48, 64, 96, 128, IconPixels];

    private readonly SettingsService _settingsService;
    private readonly BrandLogoService _store;

    /// <summary>El icono que toca mostrar ha cambiado.</summary>
    public event Action? IconChanged;

    public TaskbarIconService(SettingsService settingsService)
    {
        _settingsService = settingsService;
        _store = new BrandLogoService(Path.GetDirectoryName(settingsService.SettingsFilePath), "taskbar-icon");
    }

    public bool HasImage => _store.HasLogo;

    public bool IsActive => _settingsService.Settings.UseCustomTaskbarIcon && HasImage;

    public BrandLogoInfo? Describe() => _store.Describe();

    /// <summary>PNG cuadrado de la imagen guardada, esté activa o no; <c>null</c> si no hay o no se lee.</summary>
    public byte[]? RenderImage() => Render(_store.ReadLogoBytes());

    /// <summary>PNG que debe mostrar el sistema, o <c>null</c> para usar el icono de Enki.</summary>
    public byte[]? RenderActive() => IsActive ? RenderImage() : null;

    /// <summary>El icono activo en el formato que necesita la plataforma para la ventana y la bandeja, o
    /// <c>null</c> para usar el de Enki. Windows no reduce bien un PNG suelto: necesita un .ico con cada
    /// tamaño ya dibujado. En el resto basta el PNG.</summary>
    public byte[]? RenderActiveForPlatform() =>
        !IsActive ? null : OperatingSystem.IsWindows() ? RenderIco(_store.ReadLogoBytes()) : RenderImage();

    /// <summary>Guarda la imagen y la activa. Si falla, el icono anterior queda intacto.</summary>
    public BrandLogoImportResult Import(string sourcePath)
    {
        try
        {
            // Una cabecera válida con los píxeles rotos pasaría el filtro del almacén y dejaría el icono vacío.
            var info = new FileInfo(sourcePath);
            if (info.Exists && info.Length <= BrandLogoService.MaxSourceBytes && Render(File.ReadAllBytes(sourcePath)) is null)
                return new BrandLogoImportResult(false, BrandLogoImportFailure.UnsupportedFormat);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            LogService.Warning("No se pudo leer la imagen elegida para el icono", ex);
            return new BrandLogoImportResult(false, BrandLogoImportFailure.FileNotFound);
        }

        var result = _store.Import(sourcePath);
        if (result.Success) SetEnabled(true);
        return result;
    }

    public bool Remove()
    {
        if (!_store.Remove()) return false;
        SetEnabled(false);
        return true;
    }

    public void SetEnabled(bool enabled)
    {
        _settingsService.Settings.UseCustomTaskbarIcon = enabled && HasImage;
        _settingsService.Save();
        if (RenderActive() is { } png) LinuxDesktopIcon.Current?.Apply(png);
        else LinuxDesktopIcon.Current?.Restore();
        IconChanged?.Invoke();
    }

    /// <summary>Reaplica el icono a la entrada de escritorio al arrancar, por si una reinstalación la
    /// repuso. Sin icono propio no restaura nada: un build de desarrollo, con sus ajustes aparte, desharía
    /// el que tiene puesto la instalación real.</summary>
    public void SyncDesktopEntry()
    {
        if (LinuxDesktopIcon.Current is { } desktop && RenderActive() is { } png) desktop.Apply(png);
    }

    /// <summary>Encaja la imagen entera, centrada y sin deformar, en un cuadrado transparente.</summary>
    internal static byte[]? Render(byte[]? source)
    {
        using var original = Decode(source);
        return original is null ? null : Render(original, IconPixels);
    }

    /// <summary>Archivo .ico con la imagen encajada en cada uno de <see cref="WindowsIconSizes"/>.</summary>
    internal static byte[]? RenderIco(byte[]? source)
    {
        using var original = Decode(source);
        if (original is null) return null;

        var images = new byte[WindowsIconSizes.Length][];
        for (var i = 0; i < images.Length; i++)
        {
            if (Render(original, WindowsIconSizes[i]) is not { } png) return null;
            images[i] = png;
        }

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0);
        writer.Write((ushort)1); // 1 = icono
        writer.Write((ushort)images.Length);
        var offset = 6 + 16 * images.Length;
        for (var i = 0; i < images.Length; i++)
        {
            var side = (byte)(WindowsIconSizes[i] % 256); // el formato escribe 256 como 0
            writer.Write(side);
            writer.Write(side);
            writer.Write((ushort)0); // sin paleta, y byte reservado
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write((uint)images[i].Length);
            writer.Write((uint)offset);
            offset += images[i].Length;
        }
        foreach (var image in images) writer.Write(image);
        writer.Flush();
        return stream.ToArray();
    }

    private static SKBitmap? Decode(byte[]? source)
    {
        if (source is not { Length: > 0 }) return null;
        // SKBitmap.Decode(byte[]) lanza una excepción si los datos no son una imagen; el códec devuelve null.
        using var data = SKData.CreateCopy(source);
        using var codec = SKCodec.Create(data);
        if (codec is null) return null;
        var bitmap = SKBitmap.Decode(codec);
        if (bitmap is { Width: > 0, Height: > 0 }) return bitmap;
        bitmap?.Dispose();
        return null;
    }

    private static byte[]? Render(SKBitmap original, int side)
    {
        var scale = Math.Min(side / (float)original.Width, side / (float)original.Height);
        var width = Math.Max(1, (int)Math.Round(original.Width * scale));
        var height = Math.Max(1, (int)Math.Round(original.Height * scale));
        // Con mipmaps: reducir una foto grande de un salto sin ellos deja el icono dentado.
        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);

        using var surface = SKSurface.Create(new SKImageInfo(side, side, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (surface is null) return null;
        using var image = SKImage.FromBitmap(original);
        surface.Canvas.Clear(SKColors.Transparent);
        var left = (side - width) / 2;
        var top = (side - height) / 2;
        surface.Canvas.DrawImage(image, new SKRect(left, top, left + width, top + height), sampling);
        using var snapshot = surface.Snapshot();
        using var data = snapshot.Encode(SKEncodedImageFormat.Png, 100);
        return data?.ToArray();
    }
}
