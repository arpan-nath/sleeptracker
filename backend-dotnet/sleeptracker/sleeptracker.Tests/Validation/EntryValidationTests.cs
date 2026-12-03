using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Controllers;
using sleeptracker.Models.ViewModels.Tracking;
using sleeptracker.Models.ViewModels.Habits;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.Data;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Sleep;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Scoring;
using sleeptracker.Services.Validation;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Validation;

// Appels directs aux services, sans ModelState ni contrôleur : les règles restent obligatoires pour l'API.
public sealed class EntryValidationTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 11, 24);
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly Changes changes = new();
    private readonly IUserClock clock;
    private readonly SleepTrackingService sleep;
    private readonly HabitService habits;

    public EntryValidationTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Users.AddRange(
            new AppUser { Id = "toronto", Timezone = "America/Toronto", TargetSleepHours = 8, Goal = "Test", DateOfBirth = new(2000, 1, 1) },
            new AppUser { Id = "tokyo", Timezone = "Asia/Tokyo", TargetSleepHours = 8, Goal = "Test", DateOfBirth = new(2000, 1, 1) });
        db.SaveChanges();
        // Le 25 en UTC/Tokyo, mais encore le 24 à Toronto.
        clock = new UserClock(db, new FixedTime(), NullLogger<UserClock>.Instance);
        sleep = new SleepTrackingService(db, clock, changes, NullLogger<SleepTrackingService>.Instance);
        habits = new HabitService(db, clock, changes, NullLogger<HabitService>.Instance);
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 25, 2, 0, 0, TimeSpan.Zero);
    }
    private sealed class Changes : ISleepDataChangeHandler
    {
        public int Calls { get; private set; }
        public CancellationToken LastToken { get; private set; }
        public Task HandleAsync(string userId, IReadOnlyCollection<DateOnly> dates, CancellationToken cancellationToken = default)
        { Calls++; LastToken = cancellationToken; return Task.CompletedTask; }
    }
    private static SaveSleepEntryCommand Night => new(null, Today, new(23, 0), new(7, 0), 0, 0, 10, 10, null);
    private static SaveHabitEntryCommand Day => new(null, Today, null, 0, 0, 0, 1, 0, null);

    [Fact]
    public async Task Annulation_avant_enregistrement_necrit_rien_et_ne_recalcule_pas()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sleep.SaveAsync("toronto", Night, source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => habits.SaveAsync("toronto", Day, source.Token));

        Assert.Empty(await db.SleepEntries.ToListAsync());
        Assert.Empty(await db.HabitEntries.ToListAsync());
        Assert.Equal(0, changes.Calls);
    }

    [Fact]
    public async Task Lectures_et_suppressions_observent_annulation_et_preservent_les_entrees()
    {
        await sleep.SaveAsync("toronto", Night);
        await habits.SaveAsync("toronto", Day);
        var nightId = await db.SleepEntries.Select(e => e.Id).SingleAsync();
        var dayId = await db.HabitEntries.Select(e => e.Id).SingleAsync();
        var calls = changes.Calls;
        using var source = new CancellationTokenSource();
        source.Cancel();
        var token = source.Token;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sleep.GetEntriesAsync("toronto", token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => habits.GetEntriesAsync("toronto", token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sleep.GetEntryAsync("toronto", nightId, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => habits.GetEntryAsync("toronto", dayId, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sleep.DeleteAsync("toronto", nightId, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => habits.DeleteAsync("toronto", dayId, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => clock.GetTodayAsync("toronto", token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sleep.CalculateDurationAsync("toronto", new(23, 0), new(7, 0), 0, 0, token));

        Assert.Single(await db.SleepEntries.ToListAsync());
        Assert.Single(await db.HabitEntries.ToListAsync());
        Assert.Equal(calls, changes.Calls);
    }

    [Fact]
    public async Task Enregistrements_et_suppressions_transmettent_le_jeton_au_recalcul()
    {
        using var source = new CancellationTokenSource();
        var token = source.Token;

        await sleep.SaveAsync("toronto", Night, token);
        Assert.Equal(token, changes.LastToken);
        await habits.SaveAsync("toronto", Day, token);
        Assert.Equal(token, changes.LastToken);
        await sleep.DeleteAsync("toronto", await db.SleepEntries.Select(e => e.Id).SingleAsync(), token);
        Assert.Equal(token, changes.LastToken);
        await habits.DeleteAsync("toronto", await db.HabitEntries.Select(e => e.Id).SingleAsync(), token);
        Assert.Equal(token, changes.LastToken);
        Assert.Equal(4, changes.Calls);
    }

    public static IEnumerable<object[]> InvalidNights()
    {
        yield return [Night with { SleepOnsetMinutes = -1 }, "SleepOnsetMinutes", "out_of_range"];
        yield return [Night with { SleepOnsetMinutes = 301 }, "SleepOnsetMinutes", "out_of_range"];
        yield return [Night with { Awakenings = -1 }, "Awakenings", "out_of_range"];
        yield return [Night with { Awakenings = int.MaxValue }, "Awakenings", "out_of_range"];
        yield return [Night with { QualityRating = 0 }, "QualityRating", "out_of_range"];
        yield return [Night with { QualityRating = 11 }, "QualityRating", "out_of_range"];
        yield return [Night with { RefreshmentRating = 0 }, "RefreshmentRating", "out_of_range"];
        yield return [Night with { RefreshmentRating = 11 }, "RefreshmentRating", "out_of_range"];
        yield return [Night with { Notes = new string('x', 1001) }, "Notes", "too_long"];
        yield return [Night with { Date = Today.AddDays(1) }, "Date", "future_date"];
        yield return [Night with { WakeTime = new(23, 30), SleepOnsetMinutes = 30 }, "SleepOnsetMinutes", "invalid_duration"];
    }

    [Theory, MemberData(nameof(InvalidNights))]
    public async Task Nuit_invalide_refusee_sans_ecriture_ni_recalcul(SaveSleepEntryCommand command, string field, string code)
    {
        var result = await sleep.SaveAsync("toronto", command);
        Assert.Equal(code == "invalid_duration" ? SleepEntrySaveResult.InvalidDuration : SleepEntrySaveResult.InvalidInput, result.Status);
        Assert.Contains(result.Errors, e => e.Field == field && e.Code == code && e.MessageKey.Length > 0);
        Assert.Empty(await db.SleepEntries.ToListAsync());
        Assert.False(db.ChangeTracker.HasChanges());
        Assert.Equal(0, changes.Calls);
    }

    public static IEnumerable<object[]> InvalidHabits()
    {
        yield return [Day with { AlcoholDrinks = -1 }, "AlcoholDrinks"];
        yield return [Day with { AlcoholDrinks = 21 }, "AlcoholDrinks"];
        yield return [Day with { ScreenMinutesBeforeBed = -1 }, "ScreenMinutesBeforeBed"];
        yield return [Day with { ScreenMinutesBeforeBed = 601 }, "ScreenMinutesBeforeBed"];
        yield return [Day with { ExerciseMinutes = -1 }, "ExerciseMinutes"];
        yield return [Day with { ExerciseMinutes = 601 }, "ExerciseMinutes"];
        yield return [Day with { StressLevel = 0 }, "StressLevel"];
        yield return [Day with { StressLevel = 11 }, "StressLevel"];
        yield return [Day with { NapMinutes = -1 }, "NapMinutes"];
        yield return [Day with { NapMinutes = 301 }, "NapMinutes"];
        yield return [Day with { Notes = new string('x', 1001) }, "Notes"];
        yield return [Day with { Date = Today.AddDays(1) }, "Date"];
    }

    [Theory, MemberData(nameof(InvalidHabits))]
    public async Task Habitudes_invalides_refusees_sans_ecriture_ni_recalcul(SaveHabitEntryCommand command, string field)
    {
        var result = await habits.SaveAsync("toronto", command);
        Assert.Equal(HabitEntrySaveResult.InvalidInput, result.Status);
        Assert.Contains(result.Errors, e => e.Field == field);
        Assert.Empty(await db.HabitEntries.ToListAsync());
        Assert.False(db.ChangeTracker.HasChanges());
        Assert.Equal(0, changes.Calls);
    }

    [Fact]
    public async Task Date_validee_dans_le_fuseau_du_proprietaire_pour_les_deux_services()
    {
        var tomorrow = Today.AddDays(1);
        Assert.Equal(SleepEntrySaveResult.InvalidInput, (await sleep.SaveAsync("toronto", Night with { Date = tomorrow })).Status);
        Assert.Equal(HabitEntrySaveResult.InvalidInput, (await habits.SaveAsync("toronto", Day with { Date = tomorrow })).Status);
        Assert.Equal(SleepEntrySaveResult.Saved, (await sleep.SaveAsync("tokyo", Night with { Date = tomorrow })).Status);
        Assert.Equal(HabitEntrySaveResult.Saved, (await habits.SaveAsync("tokyo", Day with { Date = tomorrow })).Status);
    }

    [Theory]
    [InlineData(1, 20)]
    [InlineData(7, 19)]
    public async Task Les_historiques_suivent_le_fuseau_du_profil_sans_modifier_les_saisies(int month, int wakeHour)
    {
        var date = new DateOnly(2026, month, 2);
        var day = Day with { Date = date, CaffeineLastTime = new(16, 0) };
        var night = Night with { Date = date };

        Assert.Equal(SleepEntrySaveResult.Saved, (await sleep.SaveAsync("toronto", night)).Status);
        Assert.Equal(HabitEntrySaveResult.Saved, (await habits.SaveAsync("toronto", day)).Status);
        var user = (await db.Users.FindAsync("toronto"))!;
        user.Timezone = "Asia/Shanghai";
        await db.SaveChangesAsync();

        var savedNight = Assert.Single(await sleep.GetEntriesAsync("toronto"));
        var savedHabit = Assert.Single(await habits.GetEntriesAsync("toronto"));
        Assert.Equal("America/Toronto", savedNight.RecordedTimeZoneId);
        Assert.Equal("America/Toronto", savedHabit.RecordedTimeZoneId);
        Assert.Equal(new DateTimeOffset(2026, month, 2, wakeHour, 0, 0, TimeSpan.FromHours(8)), savedNight.DisplayWakeTime);
        Assert.Equal(date, DateOnly.FromDateTime(savedNight.DisplayBedtime!.Value.DateTime));
        Assert.Equal(date.AddDays(1), DateOnly.FromDateTime(savedHabit.DisplayCaffeineLastTime!.Value.DateTime));
        Assert.Equal(month == 1 ? 5 : 4, savedHabit.DisplayCaffeineLastTime.Value.Hour);
        Assert.Equal(new TimeOnly(7, 0), savedNight.WakeTime);
        Assert.Equal(new TimeOnly(16, 0), savedHabit.CaffeineLastTime);
        Assert.Equal(480, savedNight.ActualSleepMinutes);

        Assert.Equal(SleepEntrySaveResult.Saved, (await sleep.SaveAsync("toronto", night with { Id = savedNight.Id, Notes = "Modifiée" })).Status);
        Assert.Equal(HabitEntrySaveResult.Saved, (await habits.SaveAsync("toronto", day with { Id = savedHabit.Id, Notes = "Modifiée" })).Status);
        user.Timezone = "America/Toronto";
        await db.SaveChangesAsync();

        Assert.Equal(7, (await sleep.GetEntryAsync("toronto", savedNight.Id))!.DisplayWakeTime!.Value.Hour);
        Assert.Equal(16, (await habits.GetEntryAsync("toronto", savedHabit.Id))!.DisplayCaffeineLastTime!.Value.Hour);
    }

    [Theory]
    [InlineData(3, 8, 4, 11)]
    [InlineData(11, 1, 3, 12)]
    public async Task Les_deux_heures_d_une_nuit_utilisent_leur_decalage_lors_du_changement_d_heure(
        int month, int day, int bedUtcHour, int wakeUtcHour)
    {
        var date = new DateOnly(2026, month, day);
        Assert.Equal(SleepEntrySaveResult.Saved, (await sleep.SaveAsync("toronto", Night with { Date = date })).Status);
        (await db.Users.FindAsync("toronto"))!.Timezone = "UTC";
        await db.SaveChangesAsync();

        var night = Assert.Single(await sleep.GetEntriesAsync("toronto"));
        Assert.Equal(date, DateOnly.FromDateTime(night.DisplayBedtime!.Value.DateTime));
        Assert.Equal(bedUtcHour, night.DisplayBedtime.Value.Hour);
        Assert.Equal(wakeUtcHour, night.DisplayWakeTime!.Value.Hour);
        Assert.Equal(480, night.ActualSleepMinutes);
    }

    [Fact]
    public async Task Bornes_inclusives_et_notes_de_1000_caracteres_acceptees()
    {
        var notes = new string('x', 1000);
        Assert.Equal(SleepEntrySaveResult.Saved, (await sleep.SaveAsync("toronto", Night with
        { SleepOnsetMinutes = 300, Awakenings = 20, QualityRating = 1, RefreshmentRating = 1, Notes = notes })).Status);
        Assert.Equal(HabitEntrySaveResult.Saved, (await habits.SaveAsync("toronto", Day with
        { AlcoholDrinks = 20, ScreenMinutesBeforeBed = 600, ExerciseMinutes = 600, StressLevel = 10, NapMinutes = 300, Notes = notes })).Status);
        Assert.Equal(2, changes.Calls);
    }

    [Fact]
    public async Task Modification_invalide_ne_change_pas_les_entrees_existantes()
    {
        await sleep.SaveAsync("toronto", Night);
        await habits.SaveAsync("toronto", Day);
        var nightId = await db.SleepEntries.Select(x => x.Id).SingleAsync();
        var habitId = await db.HabitEntries.Select(x => x.Id).SingleAsync();
        await sleep.SaveAsync("toronto", Night with { Id = nightId, QualityRating = 11 });
        await habits.SaveAsync("toronto", Day with { Id = habitId, StressLevel = 11 });
        Assert.Equal(10, await db.SleepEntries.AsNoTracking().Select(x => x.QualityRating).SingleAsync());
        Assert.Equal(1, await db.HabitEntries.AsNoTracking().Select(x => x.StressLevel).SingleAsync());
        Assert.Equal(2, changes.Calls);
    }

    [Fact]
    public async Task Plusieurs_erreurs_sont_retournees_ensemble()
    {
        var result = await sleep.SaveAsync("toronto", Night with { QualityRating = 0, RefreshmentRating = 11, Notes = new string('x', 1001) });
        Assert.Equal(3, result.Errors.Count);
    }

    [Fact]
    public async Task Doublons_et_propriete_restent_proteges()
    {
        await sleep.SaveAsync("toronto", Night);
        await habits.SaveAsync("toronto", Day);
        Assert.Equal(SleepEntrySaveResult.DuplicateDate, (await sleep.SaveAsync("toronto", Night)).Status);
        Assert.Equal(HabitEntrySaveResult.DuplicateDate, (await habits.SaveAsync("toronto", Day)).Status);
        Assert.Equal(SleepEntrySaveResult.NotFound, (await sleep.SaveAsync("tokyo", Night with { Id = await db.SleepEntries.Select(x => x.Id).SingleAsync() })).Status);
        Assert.Equal(HabitEntrySaveResult.NotFound, (await habits.SaveAsync("tokyo", Day with { Id = await db.HabitEntries.Select(x => x.Id).SingleAsync() })).Status);
    }

    [Fact]
    public async Task Controleurs_MVC_transmettent_les_erreurs_du_service_aux_champs_et_retournent_400()
    {
        var http = new DefaultHttpContext();
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "toronto")], "test"));
        var tracking = new TrackingController(sleep, clock) { ControllerContext = new ControllerContext { HttpContext = http } };
        var response = await tracking.Save(new SleepEntryInputModel
        {
            Date = Today.AddDays(1), Bedtime = new(23, 0), WakeTime = new(7, 0),
            SleepOnsetMinutes = 0, Awakenings = 0, QualityRating = 10, RefreshmentRating = 10
        });
        Assert.IsType<ViewResult>(response);
        Assert.Equal(400, http.Response.StatusCode);
        Assert.Equal("The date cannot be in the future.", Assert.Single(tracking.ModelState["Form.Date"]!.Errors).ErrorMessage);

        var links = new sleeptracker.Services.Habits.HabitLinksService(db,
            Microsoft.Extensions.Options.Options.Create(new ScoringOptions()),
            new sleeptracker.Services.Habits.Ai.UnavailableHabitLinksWriter(),
            new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()),
            new sleeptracker.Services.Habits.HabitLinksAiGate(),
            sleeptracker.Tests.Habits.HabitLinksServiceTests.Localizer(),
            NullLogger<sleeptracker.Services.Habits.HabitLinksService>.Instance);
        var controller = new HabitsController(habits, links, clock) { ControllerContext = new ControllerContext { HttpContext = http } };
        response = await controller.Save(new HabitEntryInputModel
        {
            Date = Today, AlcoholDrinks = 0, ScreenMinutesBeforeBed = 0,
            ExerciseMinutes = 0, StressLevel = 11, NapMinutes = 0
        });
        Assert.IsType<ViewResult>(response);
        Assert.Equal(400, http.Response.StatusCode);
        Assert.Equal("Rate your stress level from 1 to 10.", Assert.Single(controller.ModelState["Form.StressLevel"]!.Errors).ErrorMessage);
        Assert.Equal(0, changes.Calls);
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }
}
