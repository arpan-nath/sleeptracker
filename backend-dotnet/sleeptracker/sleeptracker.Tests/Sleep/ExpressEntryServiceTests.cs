// Saisie express (« comme hier », #52) : ISleepTrackingService reprend la nuit de la veille, sans les notes, avec les
// mêmes règles qu'une saisie normale (date future refusée, une seule nuit par date, données de l'utilisateur seulement).
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.Data;
using sleeptracker.DTOs.Sleep;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Scoring;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Sleep;

public sealed class ExpressEntryServiceTests : IDisposable
{
    // Le 25 en UTC, mais encore le 24 à Toronto (FixedTime)
    private static readonly DateOnly Today = new(2026, 11, 24);
    private static readonly DateOnly Yesterday = Today.AddDays(-1);

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;
    private readonly Changes changes = new();
    private readonly SleepTrackingService sleep;

    public ExpressEntryServiceTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Users.AddRange(
            new AppUser { Id = "alice", Timezone = "America/Toronto", TargetSleepHours = 8, Goal = "Test", DateOfBirth = new(2000, 1, 1) },
            new AppUser { Id = "bob", Timezone = "America/Toronto", TargetSleepHours = 8, Goal = "Test", DateOfBirth = new(2000, 1, 1) });
        db.SaveChanges();
        var clock = new UserClock(db, new FixedTime(), NullLogger<UserClock>.Instance);
        sleep = new SleepTrackingService(db, clock, changes, NullLogger<SleepTrackingService>.Instance);
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    [Fact]
    public async Task Sans_nuit_la_veille_rien_n_est_propose_ni_enregistre()
    {
        AddNight("alice", Today.AddDays(-2));

        var express = await sleep.GetExpressEntryAsync("alice", Today);
        var result = await sleep.SaveLikePreviousNightAsync("alice", Today);

        Assert.Null(express.PreviousNight);
        Assert.False(express.AlreadyRecorded);
        Assert.Equal(SleepEntrySaveResult.NoPreviousNight, result.Status);
        Assert.False(await db.SleepEntries.AnyAsync(e => e.Date == Today));
        Assert.Equal(0, changes.Calls);
    }

    [Fact]
    public async Task La_nuit_est_enregistree_avec_les_valeurs_de_la_veille_sauf_les_notes()
    {
        AddNight("alice", Yesterday, notes: "Réveillé par l'orage");

        var result = await sleep.SaveLikePreviousNightAsync("alice", Today);

        Assert.Equal(SleepEntrySaveResult.Saved, result.Status);
        var saved = await db.SleepEntries.AsNoTracking().SingleAsync(e => e.UserId == "alice" && e.Date == Today);
        Assert.Equal((new TimeOnly(23, 40), new TimeOnly(6, 50), 25, 3, 6, 5),
            (saved.Bedtime, saved.WakeTime, saved.SleepOnsetMinutes, saved.Awakenings, saved.QualityRating, saved.RefreshmentRating));
        Assert.Null(saved.Notes);
        // Score de la nouvelle nuit recalculé, comme une saisie normale
        Assert.Equal(1, changes.Calls);
        Assert.True((await sleep.GetExpressEntryAsync("alice", Today)).AlreadyRecorded);
    }

    [Fact]
    public async Task Une_date_deja_saisie_est_refusee_sans_rien_ecraser()
    {
        AddNight("alice", Yesterday);
        AddNight("alice", Today, notes: "Nuit déjà saisie");

        var result = await sleep.SaveLikePreviousNightAsync("alice", Today);

        Assert.Equal(SleepEntrySaveResult.DuplicateDate, result.Status);
        Assert.Equal("Nuit déjà saisie", (await db.SleepEntries.AsNoTracking().SingleAsync(e => e.Date == Today)).Notes);
    }

    [Fact]
    public async Task Une_date_future_est_refusee_comme_une_saisie_normale()
    {
        AddNight("alice", Today);

        var result = await sleep.SaveLikePreviousNightAsync("alice", Today.AddDays(1));

        Assert.Equal(SleepEntrySaveResult.InvalidInput, result.Status);
        Assert.Contains(result.Errors, e => e.Field == nameof(SaveSleepEntryCommand.Date));
        Assert.False(await db.SleepEntries.AnyAsync(e => e.Date == Today.AddDays(1)));
    }

    [Fact]
    public async Task Sans_veille_la_vraie_raison_du_refus_est_donnee_d_abord()
    {
        AddNight("alice", Today, notes: "Nuit déjà saisie");

        // Date future : refusée comme une saisie normale, même sans nuit la veille
        var future = await sleep.SaveLikePreviousNightAsync("alice", Today.AddDays(2));
        // Nuit du jour déjà saisie et pas de veille : date déjà saisie, pas « rien à reprendre »
        var duplicate = await sleep.SaveLikePreviousNightAsync("alice", Today);

        Assert.Equal(SleepEntrySaveResult.InvalidInput, future.Status);
        Assert.Contains(future.Errors, e => e.Code == "future_date");
        Assert.Equal(SleepEntrySaveResult.DuplicateDate, duplicate.Status);
        Assert.Equal(0, changes.Calls);
    }

    [Fact]
    public async Task La_plus_petite_date_n_a_pas_de_veille_et_ne_leve_pas_d_exception()
    {
        var express = await sleep.GetExpressEntryAsync("alice", DateOnly.MinValue);
        var result = await sleep.SaveLikePreviousNightAsync("alice", DateOnly.MinValue);

        Assert.Null(express.PreviousNight);
        Assert.Equal(SleepEntrySaveResult.NoPreviousNight, result.Status);
    }

    [Fact]
    public async Task La_nuit_d_un_autre_utilisateur_n_est_jamais_reprise()
    {
        AddNight("bob", Yesterday);
        AddNight("bob", Today);

        var express = await sleep.GetExpressEntryAsync("alice", Today);
        var result = await sleep.SaveLikePreviousNightAsync("alice", Today);

        Assert.Null(express.PreviousNight);
        Assert.False(express.AlreadyRecorded);
        Assert.Equal(SleepEntrySaveResult.NoPreviousNight, result.Status);
        Assert.False(await db.SleepEntries.AnyAsync(e => e.UserId == "alice"));
    }

    private void AddNight(string userId, DateOnly date, string? notes = null)
    {
        db.SleepEntries.Add(new SleepEntry
        {
            UserId = userId, Date = date, Bedtime = new(23, 40), WakeTime = new(6, 50), SleepOnsetMinutes = 25,
            Awakenings = 3, QualityRating = 6, RefreshmentRating = 5, Notes = notes, CreatedAt = DateTime.UtcNow
        });
        db.SaveChanges();
        db.ChangeTracker.Clear();
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 25, 2, 0, 0, TimeSpan.Zero);
    }

    private sealed class Changes : ISleepDataChangeHandler
    {
        public int Calls { get; private set; }
        public Task HandleAsync(string userId, IReadOnlyCollection<DateOnly> dates, CancellationToken cancellationToken = default)
        { Calls++; return Task.CompletedTask; }
    }
}
