// Saisie express (« comme hier », #52) : ISleepTrackingService propose la nuit de la veille (données de l'utilisateur
// seulement) et ses valeurs sans les notes ; l'enregistrement passe ensuite par SaveAsync, avec les règles habituelles.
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
    public async Task Sans_nuit_la_veille_rien_n_est_propose()
    {
        AddNight("alice", Today.AddDays(-2));

        var express = await sleep.GetExpressEntryAsync("alice", Today);

        Assert.Equal(Today, express.Date);
        Assert.Null(express.PreviousNight);
        Assert.False(express.AlreadyRecorded);
    }

    [Fact]
    public async Task La_veille_est_proposee_et_ses_valeurs_reprises_sans_les_notes()
    {
        AddNight("alice", Yesterday, notes: "Réveillé par l'orage");

        var express = await sleep.GetExpressEntryAsync("alice", Today);
        var command = express.ToCommand();

        Assert.Equal(Yesterday, express.PreviousNight?.Date);
        Assert.Equal((null, Today, new TimeOnly(23, 40), new TimeOnly(6, 50), 25, 3, 6, 5, (string?)null),
            (command.Id, command.Date, command.Bedtime, command.WakeTime, command.SleepOnsetMinutes, command.Awakenings,
                command.QualityRating, command.RefreshmentRating, command.Notes));
    }

    [Fact]
    public async Task Une_fois_la_nuit_enregistree_elle_est_signalee_comme_deja_saisie()
    {
        AddNight("alice", Yesterday);
        var express = await sleep.GetExpressEntryAsync("alice", Today);

        var result = await sleep.SaveAsync("alice", express.ToCommand());
        var again = await sleep.SaveAsync("alice", express.ToCommand());

        Assert.Equal(SleepEntrySaveResult.Saved, result.Status);
        Assert.Equal(SleepEntrySaveResult.DuplicateDate, again.Status);
        Assert.True((await sleep.GetExpressEntryAsync("alice", Today)).AlreadyRecorded);
        Assert.Null((await db.SleepEntries.AsNoTracking().SingleAsync(e => e.UserId == "alice" && e.Date == Today)).Notes);
        Assert.Equal(1, changes.Calls);
    }

    [Fact]
    public async Task La_plus_petite_date_n_a_pas_de_veille_et_ne_leve_pas_d_exception()
    {
        var express = await sleep.GetExpressEntryAsync("alice", DateOnly.MinValue);

        Assert.Null(express.PreviousNight);
        Assert.Throws<InvalidOperationException>(() => express.ToCommand());
    }

    [Fact]
    public async Task La_nuit_d_un_autre_utilisateur_n_est_jamais_proposee()
    {
        AddNight("bob", Yesterday);
        AddNight("bob", Today);

        var express = await sleep.GetExpressEntryAsync("alice", Today);

        Assert.Null(express.PreviousNight);
        Assert.False(express.AlreadyRecorded);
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
