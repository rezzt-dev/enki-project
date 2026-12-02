using System;
using System.IO;
using System.Text;
using enki.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.Services;

/// <summary>Fidelidad de bytes y rechazo de escrituras destructivas con datos desechables.</summary>
public sealed class NoteTextIntegrityTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "enki-integrity-" + Guid.NewGuid().ToString("N"));

    private VaultService Vault()
    {
        var vault = new VaultService(new SettingsService(_directory));
        vault.InitializeVault(Path.Combine(_directory, "vault"), seedWelcomeNote: false);
        return vault;
    }

    [Theory]
    [InlineData(NoteTextEncoding.Utf8)]
    [InlineData(NoteTextEncoding.Utf8Bom)]
    [InlineData(NoteTextEncoding.Utf16LittleEndian)]
    [InlineData(NoteTextEncoding.Utf16BigEndian)]
    [InlineData(NoteTextEncoding.Utf32LittleEndian)]
    [InlineData(NoteTextEncoding.Utf32BigEndian)]
    public void OpenSaveAndModes_PreserveBytesAndTimestamp_ThenEditPreservesEncoding(NoteTextEncoding encoding)
    {
        var vault = Vault();
        var note = vault.CreateNote("Fidelidad");
        const string text = "---\r\n# comentario\r\nunknown: [uno, dos]\r\n---\r\n\r\nÑandú 🧠 e\u0301\n<custom>x</custom>\r\n![[nota#sección]]\r\n";
        var original = NoteTextCodec.Encode(text, encoding);
        File.WriteAllBytes(note.FullPath, original);
        File.SetLastWriteTimeUtc(note.FullPath, new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc));
        var timestamp = File.GetLastWriteTimeUtc(note.FullPath);
        var editor = new EditorViewModel(vault, note, () => { }, () => { });
        Assert.Equal(text, editor.Document.Text);
        editor.ToggleReadingModeCommand.Execute(null);
        editor.ToggleSourceModeCommand.Execute(null);
        editor.Save(text);
        Assert.Equal(original, File.ReadAllBytes(note.FullPath));
        Assert.Equal(timestamp, File.GetLastWriteTimeUtc(note.FullPath));
        editor.ToggleReadingModeCommand.Execute(null);
        editor.Document.Insert(editor.Document.TextLength, "\nEdición ñ");
        editor.OnTextChanged(editor.Document.Text);
        editor.SaveNowCommand.Execute(null);
        Assert.False(editor.IsDirty);
        Assert.Equal(NoteTextCodec.Encode(text + "\nEdición ñ", encoding), File.ReadAllBytes(note.FullPath));
        Assert.True(editor.Close());
    }

    [Theory]
    [InlineData(new byte[] { 0x63, 0x61, 0x66, 0xe9 })]
    [InlineData(new byte[] { 0xff, 0xfe, 0x41 })]
    [InlineData(new byte[] { 0xef, 0xbb, 0xbf, 0xc3 })]
    [InlineData(new byte[] { 0, 0, 0xfe, 0xff, 0, 0 })]
    public void LegacyAndMalformedUnicode_OpenProtectedAndRejectWrites(byte[] bytes)
    {
        var vault = Vault();
        var note = vault.CreateNote("Importada");
        File.WriteAllBytes(note.FullPath, bytes);
        var editor = new EditorViewModel(vault, note, () => { }, () => { });
        Assert.True(editor.IsEncodingProtected);
        Assert.True(editor.IsEditorReadOnly);
        Assert.Throws<UnsupportedNoteEncodingException>(() => vault.WriteContentChecked(note, "cambio", null));
        Assert.Equal(bytes, File.ReadAllBytes(note.FullPath));
        Assert.True(editor.Close());
    }

    [Fact]
    public void EncryptedNote_PreservesEncodingAndNeverWritesPlaintext()
    {
        var vault = Vault();
        var (session, _) = new SessionService(vault).CreateEncrypted("Privada", "prueba temporal");
        var source = Path.Combine(_directory, "Importada.md");
        var original = NoteTextCodec.Encode("# Secreto ñ\r\n", NoteTextEncoding.Utf16BigEndian);
        File.WriteAllBytes(source, original);
        var note = vault.ImportFile(source, session.RootPath);
        var fresh = vault.ReadFromDisk(note.FullPath)!.Value;
        vault.WriteContentChecked(note, fresh.Content + "Cambio", fresh.Stamp);
        var raw = File.ReadAllBytes(note.FullPath);
        Assert.NotEqual(original, raw);
        Assert.Equal(NoteTextCodec.Encode(fresh.Content + "Cambio", NoteTextEncoding.Utf16BigEndian),
            vault.EncryptionService.Decrypt(session.RootPath, raw));
    }

    [Fact]
    public void CorruptEncryptedNote_RejectsWriteAndKeepsCiphertext()
    {
        var vault = Vault();
        var (session, _) = new SessionService(vault).CreateEncrypted("Privada", "prueba temporal");
        var note = vault.CreateNote("Nota", session.RootPath);
        var raw = File.ReadAllBytes(note.FullPath);
        raw[^1] ^= 0xff;
        File.WriteAllBytes(note.FullPath, raw);
        Assert.Throws<IOException>(() => vault.WriteContentChecked(note, "NO SUSTITUIR", null));
        Assert.Equal(raw, File.ReadAllBytes(note.FullPath));
    }

    [Theory]
    [InlineData(NoteTextEncoding.Utf8)]
    [InlineData(NoteTextEncoding.Utf16LittleEndian)]
    public void IncompleteUnicode_RejectsEncodingInsteadOfReplacingCharacters(NoteTextEncoding encoding)
    {
        Assert.Throws<IOException>(() => NoteTextCodec.Encode("\ud800", encoding));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }
}
