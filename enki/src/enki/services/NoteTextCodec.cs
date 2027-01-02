using System;
using System.IO;
using System.Text;

namespace enki.Services;

/// <summary>Codificación detectada en el archivo de una nota. Enki escribe siempre UTF-8 sin BOM en las
/// notas que crea, pero una nota importada o editada con otro programa puede llevar BOM o estar en
/// UTF-16; guardar sin respetarlo cambiaría bytes que el usuario no ha tocado.</summary>
public enum NoteTextEncoding
{
    Utf8,
    Utf8Bom,
    Utf16LittleEndian,
    Utf16BigEndian,
    Utf32LittleEndian,
    Utf32BigEndian,

    /// <summary>Bytes que no forman UTF-8 válido y no llevan BOM: casi siempre Windows-1252 o
    /// ISO-8859-1. Se muestran decodificados con Windows-1252, pero no se escriben: volver a guardar
    /// exigiría elegir una codificación por el usuario y podría perder caracteres sin avisar.</summary>
    Legacy
}

/// <summary>El archivo de una nota no está en una codificación que Enki pueda volver a escribir sin
/// pérdida. Hereda de <see cref="IOException"/> para que todo camino de escritura que ya trata los
/// fallos de disco como «no se pudo guardar, el original queda intacto» lo trate igual.</summary>
public sealed class UnsupportedNoteEncodingException(string path)
    : IOException($"La nota '{path}' no está en UTF-8 ni UTF-16; Enki no la sobrescribe para no dañarla.")
{
    public string FullPath { get; } = path;
}

/// <summary>Decodifica y codifica el contenido de una nota conservando su codificación original. Es la
/// única puerta entre bytes y texto para las notas del vault: leer con <see cref="File.ReadAllText(string)"/>
/// sustituía en silencio los bytes no UTF-8 por U+FFFD y escribir con <see cref="Encoding.UTF8"/> quitaba
/// el BOM, de modo que abrir y guardar una nota sin editarla podía cambiar sus bytes.</summary>
public static class NoteTextCodec
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UnicodeEncoding Utf16Le = new(bigEndian: false, byteOrderMark: true, throwOnInvalidBytes: true);
    private static readonly UnicodeEncoding Utf16Be = new(bigEndian: true, byteOrderMark: true, throwOnInvalidBytes: true);
    private static readonly UTF32Encoding Utf32Le = new(bigEndian: false, byteOrderMark: true, throwOnInvalidCharacters: true);

    private static readonly UTF32Encoding Utf32Be = new(bigEndian: true, byteOrderMark: true, throwOnInvalidCharacters: true);

    private static readonly Lazy<Encoding> LegacyEncoding = new(() =>
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1252);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return Encoding.Latin1;
        }
    });

    /// <summary>Detecta la codificación de <paramref name="bytes"/> y devuelve el texto sin BOM.</summary>
    public static (string Text, NoteTextEncoding Encoding) Decode(ReadOnlySpan<byte> bytes)
    {
        var encoding = Detect(bytes);
        var text = encoding switch
        {
            NoteTextEncoding.Utf8 => Utf8NoBom.GetString(bytes),
            NoteTextEncoding.Utf8Bom => Utf8NoBom.GetString(bytes[3..]),
            NoteTextEncoding.Utf16LittleEndian => Utf16Le.GetString(bytes[2..]),
            NoteTextEncoding.Utf16BigEndian => Utf16Be.GetString(bytes[2..]),
            NoteTextEncoding.Utf32LittleEndian => Utf32Le.GetString(bytes[4..]),
            NoteTextEncoding.Utf32BigEndian => Utf32Be.GetString(bytes[4..]),
            _ => LegacyEncoding.Value.GetString(bytes)
        };
        return (text, encoding);
    }

    /// <summary>El mismo texto que <see cref="Decode"/>, pero escrito en <paramref name="buffer"/> cuando la
    /// nota es UTF-8, para recorrer muchas sin crear una cadena por cada una. Las demás codificaciones, poco
    /// frecuentes, pasan por <see cref="Decode"/>.</summary>
    /// <param name="bytes">Contenido del archivo.</param>
    /// <param name="buffer">Al menos tantos caracteres como bytes.</param>
    internal static ReadOnlySpan<char> DecodeForScan(ReadOnlySpan<byte> bytes, char[] buffer)
    {
        var body = bytes.StartsWith("\uFEFF"u8) ? bytes[3..] : bytes;
        var otherBom = bytes is [0xFF, 0xFE, ..] or [0xFE, 0xFF, ..];
        if (!otherBom && !body.Contains((byte)0))
        {
            try { return buffer.AsSpan(0, StrictUtf8.GetChars(body, buffer)); }
            catch (DecoderFallbackException) { /* Codificación antigua: la resuelve Decode. */ }
        }
        return Decode(bytes).Text;
    }

    /// <summary>Codifica <paramref name="text"/> en <paramref name="encoding"/>, con su BOM si lo tenía.</summary>
    /// <exception cref="UnsupportedNoteEncodingException">La codificación original es
    /// <see cref="NoteTextEncoding.Legacy"/>.</exception>
    public static byte[] Encode(string text, NoteTextEncoding encoding, string path = "")
    {
        try
        {
            return encoding switch
            {
                NoteTextEncoding.Utf8 => Utf8NoBom.GetBytes(text),
                NoteTextEncoding.Utf8Bom => WithPreamble(Utf8NoBom.GetBytes(text), [0xEF, 0xBB, 0xBF]),
                NoteTextEncoding.Utf16LittleEndian => WithPreamble(Utf16Le.GetBytes(text), Utf16Le.GetPreamble()),
                NoteTextEncoding.Utf16BigEndian => WithPreamble(Utf16Be.GetBytes(text), Utf16Be.GetPreamble()),
                NoteTextEncoding.Utf32LittleEndian => WithPreamble(Utf32Le.GetBytes(text), Utf32Le.GetPreamble()),
                NoteTextEncoding.Utf32BigEndian => WithPreamble(Utf32Be.GetBytes(text), Utf32Be.GetPreamble()),
                _ => throw new UnsupportedNoteEncodingException(path)
            };
        }
        catch (EncoderFallbackException ex)
        {
            throw new IOException("El texto contiene una secuencia Unicode incompleta; el original se conserva.", ex);
        }
    }

    /// <summary>Codificación de los bytes. El BOM manda; sin él, UTF-8 si los bytes son UTF-8 válido y
    /// <see cref="NoteTextEncoding.Legacy"/> en cualquier otro caso.</summary>
    public static NoteTextEncoding Detect(ReadOnlySpan<byte> bytes)
    {
        var encoding = DetectPreamble(bytes);
        if (encoding == NoteTextEncoding.Utf8 && bytes.Contains((byte)0)) return NoteTextEncoding.Legacy;
        try
        {
            _ = encoding switch
            {
                NoteTextEncoding.Utf8Bom => StrictUtf8.GetCharCount(bytes[3..]),
                NoteTextEncoding.Utf16LittleEndian => Utf16Le.GetCharCount(bytes[2..]),
                NoteTextEncoding.Utf16BigEndian => Utf16Be.GetCharCount(bytes[2..]),
                NoteTextEncoding.Utf32LittleEndian => Utf32Le.GetCharCount(bytes[4..]),
                NoteTextEncoding.Utf32BigEndian => Utf32Be.GetCharCount(bytes[4..]),
                _ => StrictUtf8.GetCharCount(bytes)
            };
            return encoding;
        }
        catch (DecoderFallbackException) { return NoteTextEncoding.Legacy; }
    }

    private static NoteTextEncoding DetectPreamble(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 4 && bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 0xFE && bytes[3] == 0xFF)
            return NoteTextEncoding.Utf32BigEndian;
        if (bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0 && bytes[3] == 0)
            return NoteTextEncoding.Utf32LittleEndian;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return NoteTextEncoding.Utf8Bom;
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return NoteTextEncoding.Utf16LittleEndian;
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return NoteTextEncoding.Utf16BigEndian;

        try
        {
            StrictUtf8.GetCharCount(bytes);
            return NoteTextEncoding.Utf8;
        }
        catch (DecoderFallbackException)
        {
            return NoteTextEncoding.Legacy;
        }
    }

    /// <summary>Codificación del archivo en disco, o <see cref="NoteTextEncoding.Utf8"/> si no existe
    /// (una nota nueva nace en UTF-8 sin BOM).</summary>
    public static NoteTextEncoding DetectFile(string path)
    {
        try
        {
            return File.Exists(path) ? Detect(File.ReadAllBytes(path)) : NoteTextEncoding.Utf8;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogService.Warning($"No se pudo comprobar la codificación de '{path}'", ex);
            return NoteTextEncoding.Utf8;
        }
    }

    private static byte[] WithPreamble(byte[] body, ReadOnlySpan<byte> preamble)
    {
        var result = new byte[preamble.Length + body.Length];
        preamble.CopyTo(result);
        body.CopyTo(result.AsSpan(preamble.Length));
        return result;
    }
}
