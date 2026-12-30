using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using enki.Models;
using enki.Services;
using enki.Tests.Services;
using enki.ViewModels;
using Xunit;

namespace enki.Tests.ViewModels;

/// <summary>Búsquedas globales guardadas (FC-08): filtros del motor, guardado y aplicación desde el popup,
/// fijado, borrado con confirmación, recuentos y su ajuste. Todo en un vault y un directorio temporales.</summary>
public sealed class SavedSearchTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enki-saved-search-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsService _settings;
    private readonly VaultService _vault;
    private readonly VaultSettingsService _vaultSettings;
    private readonly KanbanService _kanban;
    private readonly PolarTaskService _polarTasks;
    private readonly ReminderService _reminders;
    private readonly PolarAuthService _polarAuth;
    private readonly PinnedItemsService _pinned;
    private readonly GlobalSearchViewModel _search;

    public SavedSearchTests()
    {
        var storage = Path.Combine(_root, "config");
        _settings = new SettingsService(storage, new TestPolarCredentialStore());
        _vault = new VaultService(_settings);
        _vault.InitializeVault(Path.Combine(_root, "vault"), seedWelcomeNote: false);
        _vaultSettings = new VaultSettingsService(_vault);
        _kanban = new KanbanService(storage);
        _polarTasks = new PolarTaskService(storage);
        _reminders = new ReminderService(storage);
        _settings.Settings.PolarLinked = true;
        _settings.Save();
        _polarAuth = new PolarAuthService(_settings, baseUrl: "https://example.supabase.co", anonKey: "dummy-test-key");
        _pinned = new PinnedItemsService(_vault, _vaultSettings);
        _search = new GlobalSearchViewModel(_vault, new NoteSearchService(_vault), _kanban, _polarTasks, _reminders, _polarAuth, _ => { });
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private SavedSearchListViewModel CreateList(Action<SavedSearch>? apply = null) =>
        new(_vaultSettings, _settings, _search.Engine, _pinned, null, apply ?? (_ => { }));

    private static async Task RunSearchAsync(GlobalSearchViewModel vm)
    {
        var method = typeof(GlobalSearchViewModel).GetMethod("SearchAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
        await (Task)method.Invoke(vm, null)!;
    }

    /// <summary>Datos de ejemplo: una nota, tres tarjetas (vencida, de hoy y terminada) y un recordatorio.</summary>
    private void Seed()
    {
        File.WriteAllText(Path.Combine(_vault.VaultPath, "informe.md"), "# Informe\n\nTexto del informe.");
        var backlog = _kanban.DefaultBoard.Columns.First(c => c.Role == CoreColumnRole.Backlog);
        var done = _kanban.DefaultBoard.Columns.First(c => c.Role == CoreColumnRole.Done);
        backlog.Cards.Add(new KanbanCard { Id = "late", Title = "Informe atrasado", DueDateUtc = DateTime.Today.AddDays(-2).ToUniversalTime() });
        backlog.Cards.Add(new KanbanCard { Id = "today", Title = "Informe de hoy", DueDateUtc = DateTime.Today.ToUniversalTime() });
        backlog.Cards.Add(new KanbanCard { Id = "nodate", Title = "Informe sin fecha" });
        done.Cards.Add(new KanbanCard { Id = "done", Title = "Informe cerrado", DueDateUtc = DateTime.Today.AddDays(-3).ToUniversalTime(), CompletedAtUtc = DateTime.UtcNow });
        _kanban.Save();
        _reminders.Create("Enviar informe", string.Empty, DateTime.Today.AddDays(3).AddHours(9).ToUniversalTime(), "BellRingOutline");
    }

    // ===================== Motor =====================

    [Fact]
    public void Engine_StatusAndDueFilters_ApplyToTasksAndExcludeNotes()
    {
        Seed();
        var engine = _search.Engine;

        var overdue = engine.Search(new SavedSearch { Text = "informe", Due = SavedSearchDue.Overdue });
        Assert.Equal(["late"], overdue.Select(h => h.Id));

        var open = engine.Search(new SavedSearch { Text = "informe", Status = SavedSearchStatus.Open });
        Assert.DoesNotContain(open, h => h.Type == GlobalSearchResultType.Note);
        Assert.DoesNotContain(open, h => h.Id == "done");
        Assert.Contains(open, h => h.Type == GlobalSearchResultType.Reminder);

        var completed = engine.Search(new SavedSearch { Text = "informe", Status = SavedSearchStatus.Completed });
        Assert.Equal(["done"], completed.Select(h => h.Id));

        var noDate = engine.Search(new SavedSearch { Text = "informe", Due = SavedSearchDue.NoDate });
        Assert.Equal(["nodate"], noDate.Select(h => h.Id));

        var week = engine.Search(new SavedSearch { Due = SavedSearchDue.Next7Days });
        Assert.Contains(week, h => h.Id == "today");
        Assert.Contains(week, h => h.Type == GlobalSearchResultType.Reminder);
        Assert.DoesNotContain(week, h => h.Id == "late");
    }

    [Fact]
    public void Engine_TypeFiltersAndModuleGate()
    {
        Seed();
        var onlyNotes = new SavedSearch { Text = "informe", IncludeCards = false, IncludeTasks = false, IncludeReminders = false };
        Assert.All(_search.Engine.Search(onlyNotes), h => Assert.Equal(GlobalSearchResultType.Note, h.Type));

        var all = new SavedSearch { Text = "informe" };
        var withoutKanban = _search.Engine.Search(all, type => type != GlobalSearchResultType.KanbanCard);
        Assert.DoesNotContain(withoutKanban, h => h.Type == GlobalSearchResultType.KanbanCard);
        Assert.Equal(withoutKanban.Count, _search.Engine.Count(all, type => type != GlobalSearchResultType.KanbanCard));
    }

    [Fact]
    public void Engine_WithoutCriteria_FindsNothing()
    {
        Seed();
        Assert.Empty(_search.Engine.Search(new SavedSearch { IncludeNotes = false }));
        Assert.Equal(0, _search.Engine.Count(new SavedSearch()));
    }

    [Fact]
    public void Engine_Count_StopsAtCap()
    {
        var column = _kanban.DefaultBoard.Columns[0];
        for (var i = 0; i < GlobalSearchEngine.MaxCountedResults + 20; i++)
            column.Cards.Add(new KanbanCard { Id = "c" + i, Title = "Repetida " + i });
        Assert.Equal(GlobalSearchEngine.MaxCountedResults + 1, _search.Engine.Count(new SavedSearch { Text = "repetida" }));
        Assert.Equal("999+", new SavedSearchItemViewModel(new SavedSearch()) { Count = GlobalSearchEngine.MaxCountedResults + 1 }.CountLabel);
    }

    [Theory]
    [InlineData(SavedSearchDue.Today, 0, false, true)]
    [InlineData(SavedSearchDue.Today, 1, false, false)]
    [InlineData(SavedSearchDue.Next7Days, 6, false, true)]
    [InlineData(SavedSearchDue.Next7Days, 7, false, false)]
    [InlineData(SavedSearchDue.Overdue, -1, false, true)]
    [InlineData(SavedSearchDue.Overdue, -1, true, false)]
    public void MatchesDue_UsesLocalDays(SavedSearchDue due, int dayOffset, bool completed, bool expected)
    {
        var dueUtc = DateTime.Today.AddDays(dayOffset).ToUniversalTime();
        Assert.Equal(expected, GlobalSearchEngine.MatchesDue(due, dueUtc, completed));
    }

    // ===================== Popup =====================

    [Fact]
    public async Task Popup_FiltersRelaunchSearch_AndExplainExcludedNotes()
    {
        Seed();
        _search.SearchText = "informe";
        await RunSearchAsync(_search);
        Assert.Contains(_search.Results, r => r.Type == GlobalSearchResultType.Note);

        _search.SelectStatusCommand.Execute("Open");
        await RunSearchAsync(_search);
        Assert.DoesNotContain(_search.Results, r => r.Type == GlobalSearchResultType.Note);
        Assert.True(_search.ShowNotesExcludedHint);
        Assert.True(_search.HasActiveFilters);

        _search.ClearFiltersCommand.Execute(null);
        Assert.False(_search.HasActiveFilters);
        Assert.False(_search.ShowNotesExcludedHint);
    }

    [Fact]
    public async Task Popup_FilterOnlySearch_RunsWithoutText()
    {
        Seed();
        _search.SelectDueCommand.Execute("Overdue");
        Assert.True(_search.HasCriteria);
        await RunSearchAsync(_search);
        Assert.Equal(["late"], _search.Results.Select(r => r.Id));
    }

    [Fact]
    public void Popup_SaveRequiresList_AndCriteria()
    {
        Assert.False(_search.CanSaveSearch);
        _search.SavedSearches = CreateList();
        Assert.False(_search.CanSaveSearch);
        _search.SearchText = "informe";
        Assert.True(_search.CanSaveSearch);
    }

    [Fact]
    public void Popup_SaveForm_SavesAndShowsListWhenEmpty()
    {
        var list = CreateList();
        _search.SavedSearches = list;
        _search.Open();
        Assert.True(_search.ShowSearchPrompt);
        Assert.False(_search.ShowSavedSearches);

        _search.SearchText = "informe";
        _search.SelectStatusCommand.Execute("Open");
        _search.OpenSaveFormCommand.Execute(null);
        Assert.True(_search.IsSaveFormOpen);
        Assert.Equal("informe", _search.SaveName);

        _search.SaveName = "  ";
        _search.ConfirmSaveCommand.Execute(null);
        Assert.True(_search.HasSaveError);
        Assert.True(_search.IsSaveFormOpen);

        _search.SaveName = "Informes pendientes";
        _search.ConfirmSaveCommand.Execute(null);
        Assert.False(_search.IsSaveFormOpen);
        var saved = Assert.Single(list.Items);
        Assert.Equal(saved.Id, _search.ActiveSavedSearchId);
        Assert.Equal(SavedSearchStatus.Open, saved.Search.Status);

        _search.Open();
        Assert.True(_search.ShowSavedSearches);
        Assert.False(_search.ShowSearchPrompt);
    }

    [Fact]
    public void Popup_ApplySavedSearch_RestoresCriteria()
    {
        _search.SavedSearches = CreateList();
        var saved = new SavedSearch { Name = "Hoy", Text = "x", IncludeNotes = false, Due = SavedSearchDue.Today, Status = SavedSearchStatus.Open };

        _search.ApplySavedSearch(saved);

        Assert.True(_search.IsOpen);
        Assert.Equal("x", _search.SearchText);
        Assert.False(_search.IncludeNotes);
        Assert.Equal(SavedSearchDue.Today, _search.DueFilter);
        Assert.Equal(SavedSearchStatus.Open, _search.StatusFilter);
        Assert.Equal(saved.Id, _search.ActiveSavedSearchId);
        Assert.True(saved.HasSameCriteria(_search.CurrentCriteria));

        // Tocar un criterio desliga la búsqueda guardada: guardar ya no la pisaría por accidente.
        _search.IncludeNotes = true;
        Assert.Null(_search.ActiveSavedSearchId);
    }

    // ===================== Lista =====================

    [Fact]
    public void Save_SameName_UpdatesCriteriaKeepingId_AndPersists()
    {
        var list = CreateList();
        var first = list.Save(new SavedSearch { Text = "uno" }, "Mi búsqueda").Search!;
        var second = list.Save(new SavedSearch { Text = "dos", Due = SavedSearchDue.Overdue }, "mi BÚSQUEDA").Search!;

        Assert.Equal(first.Id, second.Id);
        var item = Assert.Single(list.Items);
        Assert.Equal("dos", item.Search.Text);

        _vaultSettings.Reload();
        var stored = Assert.Single(_vaultSettings.Settings.SavedSearches);
        Assert.Equal(first.Id, stored.Id);
        Assert.Equal(SavedSearchDue.Overdue, stored.Due);
    }

    [Theory]
    [InlineData("", "x", true)]
    [InlineData("Nombre", "", false)]
    public void Save_InvalidInput_ReturnsErrorWithoutPersisting(string name, string text, bool includeTypes)
    {
        var list = CreateList();
        var criteria = new SavedSearch { Text = text, IncludeNotes = includeTypes, IncludeCards = includeTypes, IncludeTasks = includeTypes, IncludeReminders = includeTypes };
        var result = list.Save(criteria, name);
        Assert.NotNull(result.Error);
        Assert.Empty(list.Items);
        Assert.Empty(_vaultSettings.Settings.SavedSearches);
    }

    [Fact]
    public void Save_NoTypes_ReturnsError()
    {
        var result = CreateList().Save(new SavedSearch { Text = "x", IncludeNotes = false, IncludeCards = false, IncludeTasks = false, IncludeReminders = false }, "N");
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void Save_RespectsLimit()
    {
        var list = CreateList();
        for (var i = 0; i < SavedSearchListViewModel.MaximumItems; i++)
            Assert.Null(list.Save(new SavedSearch { Text = "t" }, "B" + i).Error);
        Assert.NotNull(list.Save(new SavedSearch { Text = "t" }, "Otra").Error);
        // Actualizar una existente sigue permitido en el límite.
        Assert.Null(list.Save(new SavedSearch { Text = "nuevo" }, "B0").Error);
    }

    [Fact]
    public void Delete_AsksConfirmation_ThenRemovesAndUnpins()
    {
        var list = CreateList();
        var saved = list.Save(new SavedSearch { Text = "x" }, "Borrar").Search!;
        var item = list.Items[0];
        list.TogglePinCommand.Execute(item);
        Assert.True(item.IsPinned);
        Assert.True(_pinned.IsPinned(PinnedItemKind.GlobalSearch, saved.Id));

        list.DeleteCommand.Execute(item);
        Assert.True(item.IsDeletePending);
        Assert.Single(list.Items);

        item.CancelDeleteCommand.Execute(null);
        Assert.False(item.IsDeletePending);

        list.DeleteCommand.Execute(item);
        list.DeleteCommand.Execute(item);
        Assert.Empty(list.Items);
        Assert.Empty(_vaultSettings.Settings.SavedSearches);
        Assert.False(_pinned.IsPinned(PinnedItemKind.GlobalSearch, saved.Id));
    }

    [Fact]
    public void Pinned_ResolvesGlobalSearch_ByIdAndSurvivesRename()
    {
        var list = CreateList();
        var saved = list.Save(new SavedSearch { Text = "x" }, "Original").Search!;
        _pinned.Pin(PinnedItemKind.GlobalSearch, saved.Id);

        var resolved = Assert.Single(_pinned.Resolve([], [], [], _ => true, _vaultSettings.Settings.SavedSearches));
        Assert.Equal(PinnedItemState.Available, resolved.State);
        Assert.Equal("Original", resolved.Title);
        Assert.Same(_vaultSettings.Settings.SavedSearches[0], resolved.GlobalSearch);

        var entry = new PinnedEntryViewModel(resolved) { Search = list.Find(saved.Id) };
        Assert.Equal(Material.Icons.MaterialIconKind.Magnify, entry.Icon);
        Assert.NotNull(entry.Search);

        _vaultSettings.Settings.SavedSearches.Clear();
        Assert.Equal(PinnedItemState.Missing, _pinned.Resolve([], [], [], _ => true, _vaultSettings.Settings.SavedSearches)[0].State);
    }

    [Fact]
    public async Task Counts_FollowTheEngine_AndDisappearWhenLiveCountsOff()
    {
        Seed();
        var list = CreateList();
        list.Save(new SavedSearch { Text = "informe", Due = SavedSearchDue.Overdue }, "Vencidas");

        await list.RefreshCountsAsync();
        Assert.Equal(1, list.Items[0].Count);
        Assert.Equal("1", list.Items[0].CountLabel);

        _settings.Settings.SavedSearchLiveCounts = false;
        _settings.Save();
        Assert.False(list.LiveCountsEnabled);
        Assert.Null(list.Items[0].Count);

        await list.RefreshCountsAsync();
        Assert.Null(list.Items[0].Count);
        // Las búsquedas siguen ahí y se pueden aplicar.
        Assert.Single(list.Items);
    }

    [Fact]
    public async Task Counts_PinnedOnly_LeavesOthersUntouched()
    {
        Seed();
        var list = CreateList();
        list.Save(new SavedSearch { Text = "informe" }, "Todo");
        list.Save(new SavedSearch { Text = "informe", Due = SavedSearchDue.Overdue }, "Vencidas");
        list.TogglePinCommand.Execute(list.Items[1]);

        await list.RefreshCountsAsync(pinnedOnly: true);

        Assert.Null(list.Items[0].Count);
        Assert.Equal(1, list.Items[1].Count);
    }

    [Fact]
    public void Apply_InvokesShellCallback()
    {
        SavedSearch? applied = null;
        var list = CreateList(s => applied = s);
        list.Save(new SavedSearch { Text = "x" }, "A");
        list.ApplyCommand.Execute(list.Items[0]);
        Assert.Equal("A", applied?.Name);
    }

    [Fact]
    public void VaultSettings_WithoutSavedSearches_NormalizesToEmpty()
    {
        var settings = new VaultSettings { SavedSearches = null! };
        settings.SavedSearches = null!;
        settings.Normalize();
        Assert.NotNull(settings.SavedSearches);
        Assert.Empty(settings.SavedSearches);
    }

    [Fact]
    public void Summary_DescribesCriteria()
    {
        var summary = SavedSearchItemViewModel.BuildSummary(new SavedSearch
        {
            Text = "informe", IncludeNotes = false, IncludeReminders = false, Status = SavedSearchStatus.Open
        });
        Assert.Contains("informe", summary);
        Assert.Contains(" · ", summary);
    }
}
