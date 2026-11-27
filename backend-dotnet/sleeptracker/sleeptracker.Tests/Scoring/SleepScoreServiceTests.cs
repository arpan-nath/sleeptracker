// Tests de SleepScoreService avec EF Core sur SQLite en mémoire (vraies contraintes : index unique UserId + Date, clés).
// Chaque opération utilise un nouveau DbContext, comme une requête HTTP.
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.Models;
using sleeptracker.Services.Scoring;
using static sleeptracker.Tests.Scoring.TestData;

namespace sleeptracker.Tests.Scoring;

public sealed class SleepScoreServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> _dbOptions;

    public SleepScoreServiceTests()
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

    private async Task<T> WithService<T>(Func<ISleepScoreService, Task<T>> action, ScoringOptions? options = null)
    {
        await using var db = NewDb();
        var opts = Options.Create(options ?? new ScoringOptions());
        return await action(new SleepScoreService(db, new SleepScoreCalculator(opts), opts));
    }

    private async Task AddNightsAsync(params SleepEntry[] nights)
    {
        await using var db = NewDb();
        db.SleepEntries.AddRange(nights);
        await db.SaveChangesAsync();
    }

    private async Task<Dictionary<DateOnly, SleepScore>> ScoresAsync()
    {
        await using var db = NewDb();
        return await db.SleepScores.AsNoTracking().Where(s => s.UserId == UserId).ToDictionaryAsync(s => s.Date);
    }

    [Fact]
    public async Task Score_retourne_est_un_instantane_independant_des_recalculs()
    {
        await AddNightsAsync(Night(Day, quality: 10));
        await using var db = NewDb();
        var opts = Options.Create(new ScoringOptions());
        var service = new SleepScoreService(db, new SleepScoreCalculator(opts), opts);
        var before = (await service.ComputeAndSaveAsync(UserId, Day))!;
        var originalQuality = before.QualityScore;
        var night = await db.SleepEntries.SingleAsync();
        night.QualityRating = 2;
        await db.SaveChangesAsync();
        var after = (await service.ComputeAndSaveAsync(UserId, Day))!;

        Assert.Equal(before.Id, after.Id);
        Assert.Equal(originalQuality - 12, after.QualityScore);
        Assert.Equal(originalQuality, before.QualityScore);
        Assert.Equal(before.TotalScore, before.DurationScore + before.QualityScore + before.RoutineScore);
        Assert.Contains("\"version\":\"v0\"", before.ComponentsJson);
    }

    [Fact]
    public async Task Lecture_DTO_filtre_proprietaire_et_periode_sans_suivi_EF()
    {
        await AddNightsAsync(Night(Day.AddDays(-1)), Night(Day), Night(Day.AddDays(1)), Night(Day.AddDays(2)));
        await WithService(s => s.RecalculateAllAsync(UserId));
        await using var db = NewDb();
        db.Users.Add(new AppUser { Id = "autre", Timezone = "America/Toronto", TargetSleepHours = 8,
            Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1) });
        db.SleepScores.Add(new SleepScore { UserId = "autre", Date = Day, ComponentsJson = "{}" });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var opts = Options.Create(new ScoringOptions());
        var service = new SleepScoreService(db, new SleepScoreCalculator(opts), opts);
        var scores = await service.GetScoresAsync(UserId, Day, Day.AddDays(1));

        Assert.Equal(new[] { Day, Day.AddDays(1) }, scores.Select(s => s.Date));
        Assert.All(scores, s => Assert.Contains("\"version\":\"v0\"", s.ComponentsJson));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Insertion_enregistre_le_score_de_la_nuit()
    {
        // Nuit seule, 23:00 → 07:00, endormissement 20, 2 réveils, notes 7 / 6 :
        // durée 40, qualité 24 (voir Score_complet_d_une_nuit), régularité 15 (données insuffisantes) → 79
        await AddNightsAsync(Night(Day, sleepOnsetMinutes: 20, awakenings: 2, quality: 7, refreshment: 6));

        var saved = await WithService(s => s.ComputeAndSaveAsync(UserId, Day));

        var score = Assert.Single((await ScoresAsync()).Values);
        Assert.NotNull(saved);
        Assert.Equal((40, 24, 15, 79, 0),
            (score.DurationScore, score.QualityScore, score.RoutineScore, score.TotalScore, score.HabitScore));
        Assert.Contains("\"version\":\"v0\"", score.ComponentsJson);
        Assert.Contains("données insuffisantes", score.ComponentsJson);
    }

    [Fact]
    public async Task Mise_a_jour_garde_une_seule_ligne_par_date()
    {
        await AddNightsAsync(Night(Day, quality: 10));
        await WithService(s => s.ComputeAndSaveAsync(UserId, Day));
        var before = (await ScoresAsync())[Day];

        // La nuit est modifiée (qualité 2 → 3 points au lieu de 15), puis recalculée
        await using (var db = NewDb())
        {
            var night = await db.SleepEntries.SingleAsync();
            night.QualityRating = 2;
            await db.SaveChangesAsync();
        }
        await WithService(s => s.ComputeAndSaveAsync(UserId, Day));

        var after = Assert.Single((await ScoresAsync()).Values);
        Assert.Equal(before.Id, after.Id);
        Assert.Equal(before.QualityScore - 12, after.QualityScore);
    }

    [Fact]
    public async Task Habitudes_du_jour_sont_prises_en_compte()
    {
        await AddNightsAsync(Night(Day));
        await using (var db = NewDb())
        {
            db.HabitEntries.Add(Habit(Day, alcohol: 2)); // 100 − 10 = 90
            await db.SaveChangesAsync();
        }

        var saved = await WithService(s => s.ComputeAndSaveAsync(UserId, Day));

        Assert.Equal(90, saved!.HabitScore);
    }

    [Fact]
    public async Task Changer_une_nuit_recalcule_les_13_jours_suivants()
    {
        // 20 nuits identiques (1er au 20 janvier) → régularité 30 partout
        var first = new DateOnly(2026, 1, 1);
        await AddNightsAsync(Enumerable.Range(0, 20).Select(i => Night(first.AddDays(i))).ToArray());
        await WithService(s => s.RecalculateAllAsync(UserId));
        Assert.All((await ScoresAsync()).Values.Where(s => s.Date >= first.AddDays(2)), s => Assert.Equal(30, s.RoutineScore));

        // La nuit du 5 passe à un coucher à 02:00 : sa présence dans la fenêtre fait baisser la régularité
        // des nuits du 5 au 18 (5 + 13). Les nuits du 4 et du 19 ne la voient pas.
        var changed = first.AddDays(4);
        await using (var db = NewDb())
        {
            var night = await db.SleepEntries.SingleAsync(e => e.Date == changed);
            night.Bedtime = T("02:00");
            await db.SaveChangesAsync();
        }
        await WithService(s => s.ComputeAndSaveAsync(UserId, changed));

        var scores = await ScoresAsync();
        for (var d = changed; d <= changed.AddDays(13); d = d.AddDays(1))
            Assert.True(scores[d].RoutineScore < 30, $"{d} devait être recalculée");
        Assert.Equal(30, scores[changed.AddDays(-1)].RoutineScore);
        Assert.Equal(30, scores[changed.AddDays(14)].RoutineScore);
    }

    [Fact]
    public async Task Nuit_supprimee_supprime_son_score_et_recalcule_la_suite()
    {
        // Nuits du 10, 11 (coucher 02:00) et 12 ; la nuit du 11 est ensuite supprimée.
        var d10 = Day.AddDays(-5);
        await AddNightsAsync(Night(d10), Night(d10.AddDays(1), "02:00"), Night(d10.AddDays(2)));
        await WithService(s => s.RecalculateAllAsync(UserId));
        Assert.True((await ScoresAsync())[d10.AddDays(2)].RoutineScore < 30);

        await using (var db = NewDb())
        {
            db.SleepEntries.Remove(await db.SleepEntries.SingleAsync(e => e.Date == d10.AddDays(1)));
            await db.SaveChangesAsync();
        }
        var result = await WithService(s => s.ComputeAndSaveAsync(UserId, d10.AddDays(1)));

        // Plus de score le 11 ; le 12 n'a plus que 2 nuits dans sa fenêtre → données insuffisantes → 15
        var scores = await ScoresAsync();
        Assert.Null(result);
        Assert.False(scores.ContainsKey(d10.AddDays(1)));
        Assert.Equal(15, scores[d10.AddDays(2)].RoutineScore);
    }

    [Fact]
    public async Task Nuit_inexistante_sans_score_ne_fait_rien()
    {
        var result = await WithService(s => s.ComputeAndSaveAsync(UserId, Day));

        Assert.Null(result);
        Assert.Empty(await ScoresAsync());
    }

    [Fact]
    public async Task Recalcul_complet_applique_le_nouveau_bareme_et_retire_les_scores_orphelins()
    {
        await AddNightsAsync(Night(Day.AddDays(-1)), Night(Day));
        await using (var db = NewDb())
        {
            // Score d'une nuit qui n'existe plus
            db.SleepScores.Add(new SleepScore { UserId = UserId, Date = Day.AddDays(-30), ComponentsJson = "{}" });
            await db.SaveChangesAsync();
        }

        var count = await WithService(s => s.RecalculateAllAsync(UserId), new ScoringOptions { Version = "v1" });

        var scores = await ScoresAsync();
        Assert.Equal(2, count);
        Assert.Equal(new[] { Day.AddDays(-1), Day }, scores.Keys.Order());
        Assert.All(scores.Values, s => Assert.Contains("\"version\":\"v1\"", s.ComponentsJson));
    }

    [Fact]
    public async Task Utilisateur_inconnu_leve_une_erreur()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithService(s => s.ComputeAndSaveAsync("inconnu", Day)));
    }
}
