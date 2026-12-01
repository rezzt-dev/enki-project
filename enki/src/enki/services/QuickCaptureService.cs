using System;
using System.Globalization;
using System.IO;
using System.Linq;
using enki.Models;

namespace enki.Services;

/// <summary>
/// Escribe una idea de captura rápida directamente como <see cref="NoteFile"/>, <see cref="KanbanCard"/> o
/// <see cref="Reminder"/>. No conserva un almacén propio: el borrador pertenece al viewmodel y el resultado
/// vive desde el primer momento en el vault, el tablero o los recordatorios reales.
///
/// <para>Si llega un <see cref="CaptureParseResult"/> (FC-03), su título limpio sustituye a la primera línea
/// y la fecha, la prioridad y las etiquetas se aplican a la entidad creada. Sin él, la captura se guarda tal
/// cual se escribió, que es lo que hace <c>enki --capture</c>: nada se interpreta sin una vista previa.</para>
/// </summary>
public sealed class QuickCaptureService(VaultService vaultService, KanbanService kanbanService,
    ReminderService? reminderService = null)
{
    public const int MaximumTitleLength = 100;

    /// <summary>Icono con el que nacen los recordatorios creados desde la captura.</summary>
    public const string ReminderIcon = "BellRingOutline";

    /// <summary>Si este servicio puede crear recordatorios (la composición le pasa el servicio real).</summary>
    public bool SupportsReminders => reminderService is not null;

    /// <summary>Crea la entidad definitiva. La carpeta <c>Inbox/</c> se crea dentro del vault cuando no
    /// existe; al ir a Kanban, se rechaza un destino explícito que ya no exista. Un recordatorio exige una
    /// fecha interpretada: sin ella lanza <see cref="ArgumentException"/>.</summary>
    public QuickCaptureResult Capture(string text, QuickCaptureDestination destination, string? kanbanColumnId = null,
        string? kanbanBoardId = null, CaptureParseResult? details = null)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("La captura no puede estar vacía.", nameof(text));
        if (!vaultService.IsVaultConfigured) throw new VaultUnavailableException(vaultService.VaultPath);

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        var lines = normalized.Split('\n');
        var firstContentLine = Array.FindIndex(lines, line => !string.IsNullOrWhiteSpace(line));
        var title = BuildTitle(details?.Title is { Length: > 0 } parsedTitle ? parsedTitle : lines[firstContentLine]);
        var body = string.Join('\n', lines.Skip(firstContentLine + 1)).Trim();

        return destination switch
        {
            QuickCaptureDestination.InboxNote => CaptureNote(title, body, details),
            QuickCaptureDestination.Reminder => CaptureReminder(title, body, details),
            _ => CaptureCard(title, body, details, kanbanColumnId, kanbanBoardId)
        };
    }

    private QuickCaptureResult CaptureNote(string title, string body, CaptureParseResult? details)
    {
        var inbox = Path.Combine(vaultService.VaultPath, "Inbox");
        Directory.CreateDirectory(inbox);
        var markdown = body.Length == 0 ? $"# {title}\n" : $"# {title}\n\n{body}\n";
        if (details is not null)
        {
            // Mismo frontmatter que escribe el editor: etiquetas con NoteTagHelper y el resto como propiedades,
            // así las consultas guardadas pueden filtrar por «due» o «priority» sin nada especial.
            if (details.Tags.Count > 0) markdown = NoteTagHelper.SetTags(markdown, details.Tags);
            if (details.Date is { } date)
                markdown = NotePropertyHelper.Set(markdown, "due", details.Time is { } time
                    ? date.ToDateTime(time).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                    : date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            if (details.Priority is { } priority)
                markdown = NotePropertyHelper.Set(markdown, "priority", priority.ToString().ToLowerInvariant());
        }
        var note = vaultService.CreateNote(title, inbox, markdown);
        return new QuickCaptureResult(QuickCaptureDestination.InboxNote, note.Title, note.FullPath, null);
    }

    private QuickCaptureResult CaptureCard(string title, string body, CaptureParseResult? details,
        string? kanbanColumnId, string? kanbanBoardId)
    {
        var board = kanbanBoardId is null ? kanbanService.DefaultBoard
            : kanbanService.Boards.FirstOrDefault(b => b.Id == kanbanBoardId)
                ?? throw new InvalidOperationException("El tablero destino ya no existe.");
        var column = kanbanColumnId is null ? board.Columns.FirstOrDefault()
            : board.Columns.FirstOrDefault(c => c.Id == kanbanColumnId);
        if (column is null) throw new InvalidOperationException("La columna destino ya no existe.");
        var card = new KanbanCard
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = title,
            Description = body,
            Priority = details?.Priority ?? KanbanPriority.Medium,
            DueDateUtc = details?.DueLocal?.ToUniversalTime(),
            Tags = details?.Tags.Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? []
        };
        column.Cards.Add(card);
        try { kanbanService.Save(); }
        catch { column.Cards.Remove(card); throw; }
        return new QuickCaptureResult(QuickCaptureDestination.KanbanCard, title, null, card.Id);
    }

    private QuickCaptureResult CaptureReminder(string title, string body, CaptureParseResult? details)
    {
        if (reminderService is null) throw new InvalidOperationException("Los recordatorios no están disponibles.");
        if (details?.Date is not { } date)
            throw new ArgumentException("Un recordatorio necesita una fecha.", nameof(details));
        var moment = date.ToDateTime(details.Time ?? NaturalLanguageCaptureParser.DefaultReminderTime, DateTimeKind.Local);
        var reminder = reminderService.Create(title, body, moment.ToUniversalTime(), ReminderIcon);
        return new QuickCaptureResult(QuickCaptureDestination.Reminder, title, null, null, reminder.Id);
    }

    internal static string BuildTitle(string firstLine)
    {
        var title = firstLine.Trim().TrimStart('#').Trim();
        if (title.Length == 0) title = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture);
        return title.Length <= MaximumTitleLength ? title : title[..MaximumTitleLength].TrimEnd();
    }
}
