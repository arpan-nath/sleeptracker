// Score branché sur le suivi : SleepTrackingService et HabitService appellent SleepDataChangeHandler après chaque
// changement, qui recalcule les SleepScore puis prévient l'utilisateur. EF Core sur SQLite en mémoire, un nouveau
// DbContext par opération, comme une requête HTTP.
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Scoring;
using sleeptracker.DTOs.Sleep;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Scoring;
using static sleeptracker.Tests.Scoring.TestData;

namespace sleeptracker.Tests.Scoring;

public sealed class SleepDataChangeTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> _dbOptions;
    private readonly RecordingNotifier _notifier = new();

    public SleepDataChangeTests()
    {
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;

        using var db = NewDb();
        db.Database.EnsureCreated();
        db.Users.Add(new AppUser
        {
            Id = UserId, UserName = "demo@test", Email = "demo@test", Timezone = "America/Toronto",
            TargetSleepHours = 8, Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1)
        });
        db.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    private ApplicationDbContext NewDb() => new SqliteApplicationDbContext(_dbOptions);

    private sealed class RecordingNotifier : IScoreNotifier
    {
        public List<(string UserId, IReadOnlyList<ScoreUpdatedMessage> Scores)> Calls { get; } = [];

        public Task ScoreUpdatedAsync(string userId, IReadOnlyList<ScoreUpdatedMessage> scores, CancellationToken cancellationToken = default)
        {
            Calls.Add((userId, scores));
            return Task.CompletedTask;
        }
    }

    private SleepDataChangeHandler Handler(ApplicationDbContext db, ISleepScoreService? scores = null)
    {
        var options = Options.Create(new ScoringOptions());
        return new SleepDataChangeHandler(
            scores ?? new SleepScoreService(db, new SleepScoreCalculator(options), options),
            _notifier, options, TimeProvider.System, NullLogger<SleepDataChangeHandler>.Instance);
    }

    private async Task<T> WithTracking<T>(Func<SleepTrackingService, Task<T>> action)
    {
        await using var db = NewDb();
        return await action(new SleepTrackingService(db, Handler(db), NullLogger<SleepTrackingService>.Instance));
    }

    private async Task<T> WithHabits<T>(Func<HabitService, Task<T>> action)
    {
        await using var db = NewDb();
        return await action(new HabitService(db, Handler(db), NullLogger<HabitService>.Instance));
    }

    private static SaveSleepEntryCommand NightCommand(DateOnly date, int? id = null, string bedtime = "23:00") =>
        new(id, date, T(bedtime), T("07:00"), SleepOnsetMinutes: 0, Awakenings: 0, QualityRating: 10, RefreshmentRating: 10, Notes: null);

    private static SaveHabitEntryCommand HabitCommand(DateOnly date, int? id = null, int stress = 1) =>
        new(id, date, CaffeineLastTime: null, AlcoholDrinks: 0, ScreenMinutesBeforeBed: 0, ExerciseMinutes: 30,
            StressLevel: stress, NapMinutes: 0, Notes: null);

    private async Task<Dictionary<DateOnly, SleepScore>> ScoresAsync()
    {
        await using var db = NewDb();
        return await db.SleepScores.AsNoTracking().Where(s => s.UserId == UserId).ToDictionaryAsync(s => s.Date);
    }

    private async Task<int> NightIdAsync(DateOnly date)
    {
        await using var db = NewDb();
        return await db.SleepEntries.Where(e => e.UserId == UserId && e.Date == date).Select(e => e.Id).SingleAsync();
    }

    [Fact]
    public async Task Creation_d_une_nuit_enregistre_son_score_et_previent_l_utilisateur()
    {
        Assert.Equal(SleepEntrySaveResult.Saved, await WithTracking(s => s.SaveAsync(UserId, NightCommand(Day))));

        // 23:00 → 07:00, objectif 8 h, notes 10/10, une seule nuit : 40 + 30 + 15 (données insuffisantes)
        var score = Assert.Single(await ScoresAsync()).Value;
        Assert.Equal((Day, 85), (score.Date, score.TotalScore));

        var call = Assert.Single(_notifier.Calls);
        Assert.Equal(UserId, call.UserId);
        var message = Assert.Single(call.Scores);
        Assert.Equal((Day, 85, 40, 30, 15, 0, false),
            (message.Date, message.TotalScore, message.DurationScore, message.QualityScore, message.RoutineScore,
                message.HabitScore, message.Removed));
    }

    [Fact]
    public async Task Changer_la_date_d_une_nuit_recalcule_l_ancienne_et_la_nouvelle_date()
    {
        await WithTracking(s => s.SaveAsync(UserId, NightCommand(Day)));
        var id = await NightIdAsync(Day);

        await WithTracking(s => s.SaveAsync(UserId, NightCommand(Day.AddDays(-3), id)));

        var scores = await ScoresAsync();
        Assert.False(scores.ContainsKey(Day));
        Assert.True(scores.ContainsKey(Day.AddDays(-3)));
        var messages = _notifier.Calls[^1].Scores;
        Assert.Contains(messages, m => m.Date == Day && m.Removed);
        Assert.Contains(messages, m => m.Date == Day.AddDays(-3) && m.TotalScore == 85);
    }

    [Fact]
    public async Task Supprimer_une_nuit_supprime_son_score()
    {
        await WithTracking(s => s.SaveAsync(UserId, NightCommand(Day)));
        var id = await NightIdAsync(Day);

        Assert.True(await WithTracking(s => s.DeleteAsync(UserId, id)));

        Assert.Empty(await ScoresAsync());
        Assert.True(Assert.Single(_notifier.Calls[^1].Scores).Removed);
    }

    [Fact]
    public async Task Modifier_une_nuit_recalcule_les_13_jours_suivants_et_pas_au_dela()
    {
        // 16 nuits sans score (Day … Day+15), puis une modification de la première par le service de suivi
        await using (var db = NewDb())
        {
            db.SleepEntries.AddRange(Enumerable.Range(0, 16).Select(i => Night(Day.AddDays(i))));
            await db.SaveChangesAsync();
        }
        var id = await NightIdAsync(Day);

        await WithTracking(s => s.SaveAsync(UserId, NightCommand(Day, id, bedtime: "21:00")));

        var dates = (await ScoresAsync()).Keys.Order().ToList();
        Assert.Equal(Enumerable.Range(0, 14).Select(i => Day.AddDays(i)), dates);
        Assert.Equal(dates, _notifier.Calls[^1].Scores.Select(m => m.Date));
    }

    [Fact]
    public async Task Deux_appels_donnent_le_meme_resultat()
    {
        await WithTracking(s => s.SaveAsync(UserId, NightCommand(Day)));
        var first = await ScoresAsync();

        await using (var db = NewDb())
            await Handler(db).HandleAsync(UserId, [Day, Day]);

        var second = await ScoresAsync();
        var score = Assert.Single(second).Value;
        Assert.Equal(first[Day].Id, score.Id);
        Assert.Equal(
            (first[Day].TotalScore, first[Day].HabitScore, first[Day].ComponentsJson),
            (score.TotalScore, score.HabitScore, score.ComponentsJson));
        Assert.Equal(
            _notifier.Calls[0].Scores.Select(m => m with { CalculatedAt = default }),
            _notifier.Calls[1].Scores.Select(m => m with { CalculatedAt = default }));
    }

    [Fact]
    public async Task Une_journee_d_habitudes_met_a_jour_le_score_d_habitudes_de_la_nuit()
    {
        await WithTracking(s => s.SaveAsync(UserId, NightCommand(Day)));
        Assert.Equal(0, (await ScoresAsync())[Day].HabitScore);

        // Stress 4 : −(4 − 1) × 2 = −6 → 94
        Assert.Equal(HabitEntrySaveResult.Saved, await WithHabits(s => s.SaveAsync(UserId, HabitCommand(Day, stress: 4))));
        Assert.Equal(94, (await ScoresAsync())[Day].HabitScore);
        Assert.Equal(94, _notifier.Calls[^1].Scores.Single(m => m.Date == Day).HabitScore);

        var habitId = (await WithHabits(s => s.GetEntriesAsync(UserId))).Single().Id;
        Assert.Equal(94, (await WithHabits(s => s.GetEntryAsync(UserId, habitId)))!.HabitScore);

        Assert.True(await WithHabits(s => s.DeleteAsync(UserId, habitId)));
        var score = (await ScoresAsync())[Day];
        Assert.Equal((0, 85), (score.HabitScore, score.TotalScore));
    }

    [Fact]
    public async Task Changer_la_date_d_une_journee_d_habitudes_recalcule_les_deux_nuits()
    {
        await WithTracking(s => s.SaveAsync(UserId, NightCommand(Day)));
        await WithTracking(s => s.SaveAsync(UserId, NightCommand(Day.AddDays(1))));
        await WithHabits(s => s.SaveAsync(UserId, HabitCommand(Day, stress: 4)));
        var habitId = (await WithHabits(s => s.GetEntriesAsync(UserId))).Single().Id;

        await WithHabits(s => s.SaveAsync(UserId, HabitCommand(Day.AddDays(1), habitId, stress: 4)));

        var scores = await ScoresAsync();
        Assert.Equal((0, 94), (scores[Day].HabitScore, scores[Day.AddDays(1)].HabitScore));
    }

    [Fact]
    public async Task Un_echec_du_calcul_n_annule_pas_l_enregistrement_et_ne_previent_personne()
    {
        await using var db = NewDb();
        var tracking = new SleepTrackingService(db, Handler(db, new FailingScoreService()), NullLogger<SleepTrackingService>.Instance);

        Assert.Equal(SleepEntrySaveResult.Saved, await tracking.SaveAsync(UserId, NightCommand(Day)));

        await using var check = NewDb();
        Assert.Equal(1, await check.SleepEntries.CountAsync());
        Assert.Empty(_notifier.Calls);
    }

    [Fact]
    public async Task Un_echec_de_la_notification_n_empeche_pas_l_enregistrement_du_score()
    {
        await using var db = NewDb();
        var options = Options.Create(new ScoringOptions());
        var handler = new SleepDataChangeHandler(new SleepScoreService(db, new SleepScoreCalculator(options), options),
            new FailingNotifier(), options, TimeProvider.System, NullLogger<SleepDataChangeHandler>.Instance);
        var tracking = new SleepTrackingService(db, handler, NullLogger<SleepTrackingService>.Instance);

        Assert.Equal(SleepEntrySaveResult.Saved, await tracking.SaveAsync(UserId, NightCommand(Day)));

        Assert.Equal(85, (await ScoresAsync())[Day].TotalScore);
    }

    private sealed class FailingNotifier : IScoreNotifier
    {
        public Task ScoreUpdatedAsync(string userId, IReadOnlyList<ScoreUpdatedMessage> scores, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("connexion perdue");
    }

    private sealed class FailingScoreService : ISleepScoreService
    {
        public Task<SleepScore?> ComputeAndSaveAsync(string userId, DateOnly date, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("échec simulé");

        public Task<int> RecalculateAllAsync(string userId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("échec simulé");

        public Task<IReadOnlyList<SleepScore>> GetScoresAsync(string userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("échec simulé");
    }
}
