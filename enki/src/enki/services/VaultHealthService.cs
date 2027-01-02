using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using enki.Localization;
using enki.Models;

namespace enki.Services;

/// <summary>Tipos de problema que detecta el informe de salud del vault (FC-07).</summary>
public enum VaultHealthIssueKind
{
    BrokenLink,
    OrphanNote,
    DuplicateTitle,
    EmptyNote,
    UnusedAttachment,
    LargeFile
}

/// <summary>Un problema concreto: qué archivo, cómo se llama y el porqué en una línea (los destinos rotos, las
/// otras rutas con el mismo título o el tamaño). <see cref="CanMoveToTrash"/> marca los únicos tipos que se
/// arreglan por lotes, y siempre a la papelera.</summary>
public sealed record VaultHealthIssue(VaultHealthIssueKind Kind, string Path, string Title, string Detail, long SizeBytes = 0)
{
    public bool IsNote => Path.EndsWith(".md", StringComparison.OrdinalIgnoreCase);
    public bool CanMoveToTrash => Kind is VaultHealthIssueKind.EmptyNote or VaultHealthIssueKind.UnusedAttachment;
}

/// <summary>Preferencias del análisis. Las guarda el vault (<see cref="VaultSettings.VaultHealthLargeFileMb"/>,
/// <see cref="VaultSettings.VaultHealthIgnoreDailyNotes"/>).</summary>
public sealed record VaultHealthOptions(long LargeFileThresholdBytes, bool IgnoreDailyNotesAsOrphans, NoteTemplate? DailyTemplate = null)
{
    public static long MegabytesToBytes(int megabytes) => Math.Max(1, megabytes) * 1024L * 1024L;
}

/// <summary>Resultado de un análisis. Solo describe: nunca contiene contenido de las notas.</summary>
public sealed class VaultHealthReport
{
    public DateTime GeneratedUtc { get; init; } = DateTime.UtcNow;
    public required IReadOnlyList<VaultHealthIssue> Issues { get; init; }
    public int NotesAnalyzed { get; init; }
    public int FilesAnalyzed { get; init; }

    /// <summary>Sesiones bloqueadas que no se han leído: sus notas no cuentan, así que un enlace a ellas
    /// puede aparecer como roto y su adjunto como sin uso.</summary>
    public int LockedSessionsSkipped { get; init; }

    public long LargeFileThresholdBytes { get; init; }

    public IEnumerable<VaultHealthIssue> Of(VaultHealthIssueKind kind) => Issues.Where(i => i.Kind == kind);
    public bool IsHealthy => Issues.Count == 0;
}

/// <summary>Resultado de mover a la papelera: cuántos se movieron y cuáles se omitieron porque ya no
/// cumplían el criterio (alguien escribió en la nota o la borró entre el análisis y la confirmación).</summary>
public sealed record VaultHealthFixResult(int Moved, int Skipped, int Failed);

/// <summary>Salud del vault (FC-07): un informe local de enlaces rotos, notas huérfanas, títulos duplicados,
/// notas vacías, adjuntos sin uso y archivos muy grandes, con arreglo por lotes confirmado (solo mover a la
/// papelera, restaurable) y exportación del informe a una nota.
///
/// <para>Reutiliza lo que ya decide cada cosa en la app: el recorrido del vault con sesiones desbloqueadas
/// (<see cref="VaultService.SnapshotAllNotesAcrossVault"/>, que nunca lee una sesión bloqueada), la
/// resolución de wikilinks del editor y del panel de backlinks (<see cref="WikiLinkParser"/>, así que «roto»
/// significa lo mismo que el subrayado del editor), el criterio de huérfana del grafo (ningún enlace de entrada
/// ni de salida), la carpeta de adjuntos de cada nota (<see cref="NoteImageAttachments.FolderSuffix"/>) y la
/// papelera común (<see cref="VaultService.DeleteNote"/>/<see cref="VaultService.DeleteFile"/>).</para>
///
/// <para>Un adjunto cuenta como usado si el texto de alguna nota menciona su nombre de archivo, tal cual o
/// codificado para URL: es deliberadamente generoso, porque borrar algo que sí se usaba es peor que dejar
/// un archivo de más. Lo que se enlace desde fuera del vault no se puede ver; el informe lo advierte.</para></summary>
public sealed class VaultHealthService(VaultService vaultService)
{
    private static readonly StringComparer PathComparer = StringComparer.FromComparison(VaultService.PathComparison);

    /// <summary>Recorre el vault y analiza. Lee del disco: llamar fuera del hilo de interfaz.</summary>
    public VaultHealthReport Analyze(VaultHealthOptions options, CancellationToken token = default)
    {
        var notes = vaultService.SnapshotAllNotesAcrossVault(token);
        token.ThrowIfCancellationRequested();
        var (files, locked) = EnumerateFiles(token);
        return Analyze(notes, vaultService.ReadContentForScan, files, locked, options, token);
    }

    /// <summary>El análisis en sí. Las notas se leen de una en una con <paramref name="readContent"/> y no
    /// se retiene el texto de ninguna.</summary>
    internal static VaultHealthReport Analyze(IReadOnlyList<NoteFile> noteList, Func<NoteFile, string?> readContent,
        IReadOnlyList<FileInfo> files, int lockedSessions, VaultHealthOptions options, CancellationToken token = default)
    {
        var issues = new List<VaultHealthIssue>();
        // Adjuntos aún sin ninguna referencia: cada nota leída descarta los que nombra.
        var unreferenced = files.Where(f => IsInAttachmentFolder(f.FullName)).ToList();
        var linkIndex = new NoteLinkIndex(noteList);
        var degree = new Dictionary<string, int>(PathComparer);
        foreach (var note in noteList) degree[note.FullPath] = 0;

        foreach (var note in noteList)
        {
            token.ThrowIfCancellationRequested();
            if (readContent(note) is not { } content) continue;
            unreferenced.RemoveAll(file => IsReferenced(file.Name, content));
            var broken = new List<string>();
            foreach (var occurrence in WikiLinkParser.FindOccurrences(content))
            {
                var target = WikiLinkParser.ParseTarget(occurrence.Target).Note;
                if (target.Length == 0) continue; // [[#Sección]] apunta a la propia nota.
                var (status, resolved) = linkIndex.ResolveWithStatus(target);
                if (status == WikiLinkResolution.Broken)
                {
                    if (!broken.Contains(target, StringComparer.OrdinalIgnoreCase)) broken.Add(target);
                }
                else if (resolved is not null && !VaultService.PathsEqual(resolved.FullPath, note.FullPath))
                {
                    degree[note.FullPath]++;
                    degree[resolved.FullPath] = degree.GetValueOrDefault(resolved.FullPath) + 1;
                }
                else if (status == WikiLinkResolution.Ambiguous)
                {
                    // Un enlace ambiguo sí conecta la nota de origen: el usuario quiso enlazar algo.
                    degree[note.FullPath]++;
                }
            }
            if (broken.Count > 0)
                issues.Add(new VaultHealthIssue(VaultHealthIssueKind.BrokenLink, note.FullPath, note.Title, string.Join(", ", broken)));

            if (IsEffectivelyEmpty(content))
                issues.Add(new VaultHealthIssue(VaultHealthIssueKind.EmptyNote, note.FullPath, note.Title, string.Empty));
        }

        foreach (var note in noteList.Where(n => degree.GetValueOrDefault(n.FullPath) == 0))
        {
            if (options.IgnoreDailyNotesAsOrphans && DailyNoteNaming.TryParseDate(note.Title, options.DailyTemplate, out _)) continue;
            issues.Add(new VaultHealthIssue(VaultHealthIssueKind.OrphanNote, note.FullPath, note.Title, string.Empty));
        }

        foreach (var group in noteList.GroupBy(n => n.Title.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Key.Length > 0 && g.Count() > 1))
            foreach (var note in group)
                issues.Add(new VaultHealthIssue(VaultHealthIssueKind.DuplicateTitle, note.FullPath, note.Title,
                    group.Count().ToString(CultureInfo.InvariantCulture)));

        var unused = unreferenced.ToHashSet();
        foreach (var file in files)
        {
            token.ThrowIfCancellationRequested();
            if (unused.Contains(file))
                issues.Add(new VaultHealthIssue(VaultHealthIssueKind.UnusedAttachment, file.FullName, file.Name, string.Empty, SafeLength(file)));
            var size = SafeLength(file);
            if (size >= options.LargeFileThresholdBytes)
                issues.Add(new VaultHealthIssue(VaultHealthIssueKind.LargeFile, file.FullName, file.Name, FileSizeFormatter.Format(size), size));
        }

        return new VaultHealthReport
        {
            Issues = issues
                .OrderBy(i => i.Kind)
                .ThenByDescending(i => i.Kind == VaultHealthIssueKind.LargeFile ? i.SizeBytes : 0)
                .ThenBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            NotesAnalyzed = noteList.Count,
            FilesAnalyzed = files.Count,
            LockedSessionsSkipped = lockedSessions,
            LargeFileThresholdBytes = options.LargeFileThresholdBytes
        };
    }

    /// <summary>Una nota vacía no tiene texto después del frontmatter, salvo, como mucho, un único
    /// encabezado: lo que deja «nueva nota» si no se escribe nada.</summary>
    internal static bool IsEffectivelyEmpty(string content)
    {
        var body = StripFrontmatter(content).Trim();
        if (body.Length == 0) return true;
        var lines = body.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        return lines.Count == 1 && System.Text.RegularExpressions.Regex.IsMatch(lines[0], @"^#{1,6}\s+\S",
            System.Text.RegularExpressions.RegexOptions.None, RegexSafety.MatchTimeout);
    }

    private static string StripFrontmatter(string content)
    {
        var text = content.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (!text.StartsWith("---\n", StringComparison.Ordinal)) return text;
        var end = text.IndexOf("\n---", 4, StringComparison.Ordinal);
        if (end < 0) return text;
        var after = text.IndexOf('\n', end + 4);
        return after < 0 ? string.Empty : text[(after + 1)..];
    }

    private static bool IsInAttachmentFolder(string path)
    {
        var directory = System.IO.Path.GetDirectoryName(path);
        while (!string.IsNullOrEmpty(directory))
        {
            if (System.IO.Path.GetFileName(directory).EndsWith(NoteImageAttachments.FolderSuffix, StringComparison.OrdinalIgnoreCase)) return true;
            directory = System.IO.Path.GetDirectoryName(directory);
        }
        return false;
    }

    private static bool IsReferenced(string fileName, string content) =>
        content.Contains(fileName, StringComparison.OrdinalIgnoreCase)
        || content.Contains(Uri.EscapeDataString(fileName), StringComparison.OrdinalIgnoreCase)
        || content.Contains(fileName.Replace(" ", "%20", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);

    private static long SafeLength(FileInfo file)
    {
        try { return file.Length; }
        catch (IOException) { return 0; }
    }

    /// <summary>Todos los archivos visibles de la raíz y de las sesiones desbloqueadas, carpetas de adjuntos
    /// incluidas. Las carpetas internas (<c>.trash</c>, <c>.enki</c>…) no cuentan.</summary>
    private (List<FileInfo> Files, int LockedSessions) EnumerateFiles(CancellationToken token)
    {
        var files = new List<FileInfo>();
        var locked = 0;
        var root = vaultService.VaultPath;
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return (files, 0);
        files.AddRange(SafeEnumerate(root));

        var sessionsRoot = System.IO.Path.Combine(root, ".sessions");
        if (!Directory.Exists(sessionsRoot)) return (files, 0);
        foreach (var sessionDir in SafeDirectories(sessionsRoot))
        {
            token.ThrowIfCancellationRequested();
            if (vaultService.IsPathInLockedSession(System.IO.Path.Combine(sessionDir, "probe.md")))
            {
                locked++;
                continue;
            }
            files.AddRange(SafeEnumerate(sessionDir));
        }
        return (files, locked);
    }

    private static List<FileInfo> SafeEnumerate(string root)
    {
        try { return VaultService.EnumerateVisibleFileInfos(root, recursive: true, includeNoteAttachments: true).ToList(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    private static List<string> SafeDirectories(string root)
    {
        try { return Directory.EnumerateDirectories(root).ToList(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>Mueve a la papelera los problemas indicados que se puedan arreglar así, comprobando antes cada
    /// uno: el archivo sigue existiendo, no está en una sesión bloqueada y, si es una nota, sigue vacía. Lo que
    /// ya no cumple el criterio se omite en vez de borrarse.</summary>
    public VaultHealthFixResult MoveToTrash(IEnumerable<VaultHealthIssue> issues)
    {
        int moved = 0, skipped = 0, failed = 0;
        foreach (var issue in issues.Where(i => i.CanMoveToTrash).DistinctBy(i => i.Path, PathComparer))
        {
            try
            {
                if (!File.Exists(issue.Path) || vaultService.IsPathInLockedSession(issue.Path))
                {
                    skipped++;
                    continue;
                }

                if (issue.Kind == VaultHealthIssueKind.EmptyNote)
                {
                    if (vaultService.GetNote(issue.Path) is not { } note || !IsEffectivelyEmpty(File.ReadAllText(issue.Path)))
                    {
                        skipped++;
                        continue;
                    }
                    vaultService.DeleteNote(note);
                }
                else
                {
                    var info = new FileInfo(issue.Path);
                    vaultService.DeleteFile(new VaultFile { FullPath = issue.Path, SizeBytes = info.Length, ModifiedUtc = info.LastWriteTimeUtc });
                }
                moved++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SessionLockedException)
            {
                LogService.Warning($"Salud del vault: no se pudo mover {issue.Path} a la papelera", ex);
                failed++;
            }
        }
        return new VaultHealthFixResult(moved, skipped, failed);
    }

    /// <summary>Guarda el informe como una nota Markdown en la raíz del vault y la devuelve. Las rutas van
    /// relativas al vault, sin contenido de ninguna nota.</summary>
    public NoteFile ExportReport(VaultHealthReport report)
    {
        var loc = LocalizationService.Instance;
        var date = report.GeneratedUtc.ToLocalTime();
        var title = string.Format(CultureInfo.CurrentCulture, loc["VaultHealth_Export_NoteTitle"], date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return vaultService.CreateNote(title, vaultService.VaultPath, BuildReportMarkdown(report, vaultService.VaultPath, title));
    }

    internal static string BuildReportMarkdown(VaultHealthReport report, string vaultRoot, string title)
    {
        var loc = LocalizationService.Instance;
        var culture = CultureInfo.CurrentCulture;
        var sb = new StringBuilder();
        sb.Append("# ").AppendLine(title).AppendLine();
        sb.AppendLine(string.Format(culture, loc["VaultHealth_Summary"], report.NotesAnalyzed, report.FilesAnalyzed,
            report.GeneratedUtc.ToLocalTime().ToString("g", culture)));
        if (report.LockedSessionsSkipped > 0)
            sb.AppendLine().AppendLine("> " + string.Format(culture, loc["VaultHealth_LockedSessionsSkipped"], report.LockedSessionsSkipped));
        if (report.IsHealthy)
        {
            sb.AppendLine().AppendLine(loc["VaultHealth_Healthy"]);
            return sb.ToString();
        }

        foreach (var kind in Enum.GetValues<VaultHealthIssueKind>())
        {
            var items = report.Of(kind).ToList();
            if (items.Count == 0) continue;
            sb.AppendLine().Append("## ").Append(loc["VaultHealth_Kind_" + kind]).Append(" (").Append(items.Count.ToString(culture)).AppendLine(")").AppendLine();
            foreach (var item in items)
            {
                var relative = System.IO.Path.GetRelativePath(vaultRoot, item.Path).Replace(System.IO.Path.DirectorySeparatorChar, '/');
                var link = item.IsNote && !relative.StartsWith('.')
                    ? "[[" + System.IO.Path.GetFileNameWithoutExtension(item.Path) + "]]"
                    : "`" + relative + "`";
                sb.Append("- ").Append(link);
                if (item.Detail.Length > 0)
                    sb.Append(" — ").Append(kind == VaultHealthIssueKind.DuplicateTitle
                        ? string.Format(culture, loc["VaultHealth_Detail_Duplicate"], item.Detail)
                        : kind == VaultHealthIssueKind.BrokenLink ? string.Format(culture, loc["VaultHealth_Detail_Broken"], item.Detail) : item.Detail);
                sb.AppendLine();
            }
        }
        return sb.ToString();
    }
}
