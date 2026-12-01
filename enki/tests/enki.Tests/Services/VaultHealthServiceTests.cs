using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using enki.Models;
using enki.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.Services;

/// <summary>Salud del vault (FC-07): cada detección, el arreglo por lotes con revalidación, la exportación
/// del informe y el viewmodel de Ajustes. Todo en un vault temporal.</summary>
public sealed class VaultHealthServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-health-" + Guid.NewGuid().ToString("N"));
    private readonly VaultService _vault;
    private readonly VaultSettingsService _vaultSettings;
    private readonly VaultHealthService _service;

    public VaultHealthServiceTests()
    {
        var settings = new SettingsService(Path.Combine(_root, "config"));
        _vault = new VaultService(settings);
        _vault.InitializeVault(Path.Combine(_root, "vault"), seedWelcomeNote: false);
        _vaultSettings = new VaultSettingsService(_vault);
        _service = new VaultHealthService(_vault);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private string Write(string relative, string content)
    {
        var path = Path.Combine(_vault.VaultPath, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    private static VaultHealthOptions Options(long threshold = 1024 * 1024, bool ignoreDaily = true) => new(threshold, ignoreDaily);

    [Fact]
    public void Analyze_DetectsBrokenLinksAndOrphans()
    {
        Write("A.md", "# A\n\nVer [[B]] y [[Inexistente]] y [[Otra#Sección]] y [[#local]].");
        Write("B.md", "# B\n\nTexto.");
        Write("Suelta.md", "# Suelta\n\nNada enlaza aquí.");

        var report = _service.Analyze(Options());

        var broken = Assert.Single(report.Of(VaultHealthIssueKind.BrokenLink));
        Assert.Equal("A", broken.Title);
        Assert.Equal("Inexistente, Otra", broken.Detail);
        Assert.Equal(["Suelta"], report.Of(VaultHealthIssueKind.OrphanNote).Select(i => i.Title));
        Assert.Equal(3, report.NotesAnalyzed);
    }

    [Fact]
    public void Analyze_DailyNotesAsOrphans_FollowsOption()
    {
        Write("2026-03-10.md", "# 2026-03-10\n\nDiario.");

        Assert.Empty(_service.Analyze(Options(ignoreDaily: true)).Of(VaultHealthIssueKind.OrphanNote));
        Assert.Single(_service.Analyze(Options(ignoreDaily: false)).Of(VaultHealthIssueKind.OrphanNote));
    }

    [Fact]
    public void Analyze_DetectsDuplicateTitlesAndEmptyNotes()
    {
        Write("Uno/Reunión.md", "# Reunión\n\nAcuerdos.");
        Write("Dos/Reunión.md", "# Reunión\n\nOtros acuerdos.");
        Write("Vacía.md", "---\ntags: [x]\n---\n# Vacía\n\n");
        Write("ConTexto.md", "# ConTexto\n\nalgo");

        var report = _service.Analyze(Options());

        Assert.Equal(2, report.Of(VaultHealthIssueKind.DuplicateTitle).Count());
        Assert.All(report.Of(VaultHealthIssueKind.DuplicateTitle), i => Assert.Equal("2", i.Detail));
        Assert.Equal(["Vacía"], report.Of(VaultHealthIssueKind.EmptyNote).Select(i => i.Title));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("   \n\n", true)]
    [InlineData("# Título\n", true)]
    [InlineData("---\na: 1\n---\n", true)]
    [InlineData("# Título\n\nUna línea", false)]
    [InlineData("#etiqueta", false)]
    [InlineData("- [ ] tarea", false)]
    public void IsEffectivelyEmpty_Cases(string content, bool expected) =>
        Assert.Equal(expected, VaultHealthService.IsEffectivelyEmpty(content));

    [Fact]
    public void Analyze_UnusedAttachments_AreConservative()
    {
        Write("Nota.md", "# Nota\n\n![](Nota.attachments/usada.png)\n[doc](Nota.attachments/mi%20informe.pdf)");
        Write("Nota.attachments/usada.png", "png");
        Write("Nota.attachments/mi informe.pdf", "pdf");
        Write("Nota.attachments/huerfana.png", "png");
        Write("fuera-de-adjuntos.png", "png");

        var report = _service.Analyze(Options());

        var unused = Assert.Single(report.Of(VaultHealthIssueKind.UnusedAttachment));
        Assert.Equal("huerfana.png", unused.Title);
        Assert.True(unused.CanMoveToTrash);
    }

    [Fact]
    public void Analyze_LargeFiles_RespectThreshold()
    {
        Write("grande.bin", new string('x', 4096));
        Write("pequeño.bin", "x");

        var report = _service.Analyze(Options(threshold: 2048));

        var large = Assert.Single(report.Of(VaultHealthIssueKind.LargeFile));
        Assert.Equal("grande.bin", large.Title);
        Assert.Equal(4096, large.SizeBytes);
        Assert.Empty(_service.Analyze(Options(threshold: 1024 * 1024)).Of(VaultHealthIssueKind.LargeFile));
    }

    [Fact]
    public void Analyze_HealthyVault()
    {
        Write("A.md", "# A\n\n[[B]]");
        Write("B.md", "# B\n\n[[A]]");
        var report = _service.Analyze(Options());
        Assert.True(report.IsHealthy);
    }

    [Fact]
    public void MoveToTrash_RevalidatesEachItem()
    {
        var empty = Write("Vacía.md", "# Vacía\n");
        var nowFull = Write("Llena.md", "# Llena\n");
        var attachment = Write("N.attachments/x.png", "png");
        Write("N.md", "# N\n\ntexto");
        var report = _service.Analyze(Options());
        var fixable = report.Issues.Where(i => i.CanMoveToTrash).ToList();
        Assert.Equal(3, fixable.Count);

        File.WriteAllText(nowFull, "# Llena\n\nAhora tiene texto.");
        // Las huérfanas no son arreglables: pasarlas no mueve nada.
        var result = _service.MoveToTrash(report.Issues);

        Assert.Equal(2, result.Moved);
        Assert.Equal(1, result.Skipped);
        Assert.False(File.Exists(empty));
        Assert.False(File.Exists(attachment));
        Assert.True(File.Exists(nowFull));
        Assert.Contains(_vault.GetTrashedNotes(), n => n.Title == "Vacía");
        Assert.Contains(_vault.GetTrashedFiles(), f => f.FileName == "x.png");
    }

    [Fact]
    public void ExportReport_CreatesNoteWithSections()
    {
        Write("A.md", "# A\n\n[[Falta]]");
        var report = _service.Analyze(Options());

        var note = _service.ExportReport(report);

        Assert.True(File.Exists(note.FullPath));
        var content = File.ReadAllText(note.FullPath);
        Assert.Contains("[[A]]", content);
        Assert.Contains("Falta", content);
        Assert.Contains("## ", content);
    }

    // ===================== Viewmodel =====================

    private VaultHealthViewModel CreateViewModel() => new(_service, _vault, _vaultSettings, null, null);

    [Fact]
    public async Task ViewModel_AnalyzeGroupsAndMovesConfirmedSelection()
    {
        Write("Vacía.md", "# Vacía\n");
        Write("Otra vacía.md", "");
        var vm = CreateViewModel();
        Assert.False(vm.HasReport);

        await vm.AnalyzeAsync();

        Assert.True(vm.HasReport);
        Assert.True(vm.HasIssues);
        var group = vm.Groups.Single(g => g.Kind == VaultHealthIssueKind.EmptyNote);
        Assert.True(group.CanMoveToTrash);
        Assert.False(group.HasSelection);

        group.RequestMoveCommand.Execute(null);
        Assert.False(group.IsConfirmPending);

        group.Items[0].IsSelected = true;
        group.RequestMoveCommand.Execute(null);
        Assert.True(group.IsConfirmPending);
        group.CancelMoveCommand.Execute(null);
        Assert.False(group.IsConfirmPending);
        Assert.Equal(2, _vault.GetAllNotesAcrossVault().Count);

        group.RequestMoveCommand.Execute(null);
        await vm.MoveToTrashAsync(group);

        Assert.Single(_vault.GetAllNotesAcrossVault());
        Assert.Single(vm.Groups.Single(g => g.Kind == VaultHealthIssueKind.EmptyNote).Items);
    }

    [Fact]
    public async Task ViewModel_PreferencesPersistPerVault_AndReloadClearsReport()
    {
        Write("A.md", "# A\n\nx");
        var vm = CreateViewModel();
        vm.LargeFileThresholdMb = 50;
        vm.IgnoreDailyNotes = false;
        vm.LargeFileThresholdMb = 999_999;

        _vaultSettings.Reload();
        Assert.Equal(VaultSettings.MaxVaultHealthLargeFileMb, _vaultSettings.Settings.VaultHealthLargeFileMb);
        Assert.False(_vaultSettings.Settings.VaultHealthIgnoreDailyNotes);

        await vm.AnalyzeAsync();
        Assert.True(vm.HasReport);
        vm.ReloadForVault();
        Assert.False(vm.HasReport);
        Assert.Empty(vm.Groups);
    }

    [Fact]
    public async Task ViewModel_OpenIssue_RoutesNotesAndFiles()
    {
        Write("Suelta.md", "# Suelta\n\nx");
        Write("grande.bin", new string('x', 2 * 1024 * 1024));
        string? opened = null, revealed = null;
        var vm = CreateViewModel();
        vm.LargeFileThresholdMb = 1;
        vm.OpenNote = p => opened = p;
        vm.RevealFile = p => revealed = p;

        await vm.AnalyzeAsync();
        vm.Groups.Single(g => g.Kind == VaultHealthIssueKind.OrphanNote).Items[0].OpenCommand.Execute(null);
        vm.Groups.Single(g => g.Kind == VaultHealthIssueKind.LargeFile).Items[0].OpenCommand.Execute(null);

        Assert.EndsWith("Suelta.md", opened);
        Assert.EndsWith("grande.bin", revealed);
    }

    [Fact]
    public void VaultSettings_Normalize_RepairsThreshold()
    {
        var settings = new VaultSettings { VaultHealthLargeFileMb = 0 };
        settings.Normalize();
        Assert.Equal(VaultSettings.DefaultVaultHealthLargeFileMb, settings.VaultHealthLargeFileMb);
    }
}
