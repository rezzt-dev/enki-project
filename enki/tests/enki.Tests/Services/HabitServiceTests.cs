using System;
using System.IO;
using enki.Models;
using enki.Services;
using Xunit;

namespace enki.Tests.Services;

/// <summary>Covers <see cref="HabitService"/> — same per-vault persistence contract as
/// <see cref="VaultSettingsServiceTests"/> (<c>&lt;vault&gt;/.enki/habits.json</c>), plus the
/// completion/applicability rules propuesta 13 (docs/propuesta-nuevas-funcionalidades.md §13) is built on.</summary>
public class HabitServiceTests : IDisposable
{
    private readonly string _storageDirectory =
        Path.Combine(Path.GetTempPath(), "enki-tests-" + Guid.NewGuid().ToString("N"));

    private readonly string _vaultPath;

    public HabitServiceTests()
    {
        _vaultPath = Path.Combine(_storageDirectory, "vault");
    }

    public void Dispose()
    {
        if (Directory.Exists(_storageDirectory)) Directory.Delete(_storageDirectory, recursive: true);
    }

    private VaultService CreateVault()
    {
        var settings = new SettingsService(_storageDirectory);
        var vault = new VaultService(settings);
        vault.InitializeVault(_vaultPath, seedWelcomeNote: false);
        return vault;
    }

    [Fact]
    public void AddHabit_PersistsAcrossInstancesOfTheSameVault()
    {
        var vault = CreateVault();
        var first = new HabitService(vault);
        first.AddHabit("Meditar", HabitFrequency.Daily, []);

        var second = new HabitService(vault);

        Assert.Single(second.Store.Habits);
        Assert.Equal("Meditar", second.Store.Habits[0].Name);
    }

    [Fact]
    public void Save_WritesInsideTheVaultFolder_AsItsOwnFile()
    {
        var vault = CreateVault();
        var service = new HabitService(vault);
        service.AddHabit("Leer", HabitFrequency.Daily, []);

        var habitsPath = Path.Combine(_vaultPath, ".enki", "habits.json");
        Assert.True(File.Exists(habitsPath));
        Assert.Contains("Leer", File.ReadAllText(habitsPath));
    }

    [Fact]
    public void ToggleCompletion_TwiceOnTheSameDate_AddsThenRemoves()
    {
        var service = new HabitService(CreateVault());
        var habit = service.AddHabit("Meditar", HabitFrequency.Daily, []);
        var date = new DateOnly(2026, 3, 1);

        service.ToggleCompletion(habit, date);
        Assert.True(HabitService.IsCompleted(habit, date));

        service.ToggleCompletion(habit, date);
        Assert.False(HabitService.IsCompleted(habit, date));
    }

    [Fact]
    public void ArchiveHabit_KeepsCompletedDates_ButMarksArchived()
    {
        var service = new HabitService(CreateVault());
        var habit = service.AddHabit("Meditar", HabitFrequency.Daily, []);
        var date = new DateOnly(2026, 3, 1);
        service.ToggleCompletion(habit, date);

        service.ArchiveHabit(habit);

        Assert.True(habit.Archived);
        Assert.True(HabitService.IsCompleted(habit, date));
    }

    [Theory]
    [InlineData(HabitFrequency.Daily)]
    [InlineData(HabitFrequency.Weekly)]
    public void IsApplicable_DailyOrWeekly_AppliesToEveryDay(HabitFrequency frequency)
    {
        var service = new HabitService(CreateVault());
        var habit = service.AddHabit("Hábito", frequency, []);

        Assert.True(HabitService.IsApplicable(habit, new DateOnly(2026, 3, 2))); // lunes
        Assert.True(HabitService.IsApplicable(habit, new DateOnly(2026, 3, 7))); // sábado
    }

    [Fact]
    public void IsApplicable_SpecificDays_OnlyAppliesToChosenWeekdays()
    {
        var service = new HabitService(CreateVault());
        var habit = service.AddHabit("Gimnasio", HabitFrequency.SpecificDays, [DayOfWeek.Monday, DayOfWeek.Wednesday]);

        Assert.True(HabitService.IsApplicable(habit, new DateOnly(2026, 3, 2)));  // lunes
        Assert.False(HabitService.IsApplicable(habit, new DateOnly(2026, 3, 3))); // martes
        Assert.True(HabitService.IsApplicable(habit, new DateOnly(2026, 3, 4)));  // miércoles
    }

    [Fact]
    public void UpdateHabit_ChangingFrequencyAwayFromSpecificDays_ClearsSpecificDays()
    {
        var service = new HabitService(CreateVault());
        var habit = service.AddHabit("Gimnasio", HabitFrequency.SpecificDays, [DayOfWeek.Monday]);

        service.UpdateHabit(habit, "Gimnasio", HabitFrequency.Daily, []);

        Assert.Empty(habit.SpecificDays);
    }

    [Fact]
    public void Reload_PicksUpTheNewlyActiveVaultsOwnHabits()
    {
        var settingsService = new SettingsService(_storageDirectory);
        var vaultService = new VaultService(settingsService);

        var vaultAPath = Path.Combine(_storageDirectory, "vault-a");
        var vaultBPath = Path.Combine(_storageDirectory, "vault-b");
        vaultService.InitializeVault(vaultAPath, seedWelcomeNote: false);
        var habitService = new HabitService(vaultService);
        habitService.AddHabit("Solo en A", HabitFrequency.Daily, []);

        vaultService.SetVaultPath(vaultBPath);
        habitService.Reload();

        Assert.Empty(habitService.Store.Habits);
    }

    [Fact]
    public void Load_CorruptFile_FallsBackToEmptyStoreInsteadOfThrowing()
    {
        var vault = CreateVault();
        var enkiDir = Path.Combine(_vaultPath, ".enki");
        Directory.CreateDirectory(enkiDir);
        File.WriteAllText(Path.Combine(enkiDir, "habits.json"), "{ not valid json ");

        var service = new HabitService(vault);

        Assert.Empty(service.Store.Habits);
    }

    private static Habit StreakHabit(HabitFrequency frequency, params DateOnly[] done) => new()
    {
        Id = "h", Name = "Leer", Frequency = frequency, CompletedDates = [.. done]
    };

    [Fact]
    public void Streak_Daily_CountsConsecutiveDays_AndTodayPendingDoesNotBreakIt()
    {
        var today = new DateOnly(2026, 12, 10);
        // Tramo de tres días terminado ayer (hoy aún sin hacer) y un tramo antiguo de cuatro.
        var habit = StreakHabit(HabitFrequency.Daily,
            today.AddDays(-1), today.AddDays(-2), today.AddDays(-3),
            today.AddDays(-10), today.AddDays(-11), today.AddDays(-12), today.AddDays(-13));

        Assert.Equal((3, 4), HabitService.Streak(habit, today));

        habit.CompletedDates.Add(today);
        Assert.Equal((4, 4), HabitService.Streak(habit, today));
    }

    [Fact]
    public void Streak_Daily_GapBeforeYesterday_ResetsCurrent()
    {
        var today = new DateOnly(2026, 12, 10);
        var habit = StreakHabit(HabitFrequency.Daily, today.AddDays(-2), today.AddDays(-3));

        Assert.Equal((0, 2), HabitService.Streak(habit, today));
    }

    [Fact]
    public void Streak_Weekly_CountsWeeksWithAtLeastOneCompletion()
    {
        var today = new DateOnly(2026, 12, 10); // jueves; la semana empieza el lunes 7
        var habit = StreakHabit(HabitFrequency.Weekly,
            new DateOnly(2026, 12, 2), new DateOnly(2026, 11, 24), new DateOnly(2026, 11, 26));

        // Esta semana aún no se ha hecho, pero las dos anteriores sí: la racha sigue viva.
        Assert.Equal((2, 2), HabitService.Streak(habit, today));
    }

    [Fact]
    public void Streak_SpecificDays_SkipsDaysTheHabitDoesNotApply()
    {
        var today = new DateOnly(2026, 12, 10); // jueves
        var habit = StreakHabit(HabitFrequency.SpecificDays,
            new DateOnly(2026, 12, 8), new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 1));
        habit.SpecificDays = [DayOfWeek.Tuesday, DayOfWeek.Thursday];

        Assert.Equal((3, 3), HabitService.Streak(habit, today));
    }

    [Fact]
    public void Streak_NoCompletions_IsZero()
    {
        Assert.Equal((0, 0), HabitService.Streak(StreakHabit(HabitFrequency.Daily), new DateOnly(2026, 12, 10)));
    }
}
