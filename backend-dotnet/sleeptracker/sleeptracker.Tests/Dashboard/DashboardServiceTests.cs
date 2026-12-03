// DashboardService : période, moyennes, régularité, dernier score, score d'habitudes, crédits, isolement.
// EF Core sur SQLite en mémoire. Valeurs attendues calculées à la main dans les commentaires.
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Scoring;
using sleeptracker.Tests.Scoring;
using static sleeptracker.Tests.Scoring.TestData;

namespace sleeptracker.Tests.Dashboard;

public sealed class DashboardServiceTests : IDisposable
{
    private const string OtherUserId = "user-2";
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> _dbOptions;

    public DashboardServiceTests()
    {
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;

        using var db = NewDb();
        db.Database.EnsureCreated();
        foreach (var (id, goal) in new[] { (UserId, "Me coucher avant 23 h"), (OtherUserId, "Autre") })
        {
            db.Users.Add(new AppUser
            {
                Id = id, UserName = id, Email = $"{id}@test", Timezone = "America/Toronto",
                TargetSleepHours = 8, Goal = goal, DateOfBirth = new DateOnly(2000, 1, 1)
            });
        }
        db.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    private ApplicationDbContext NewDb() => new SqliteApplicationDbContext(_dbOptions);

    private async Task<sleeptracker.DTOs.Dashboard.DashboardDto> GetAsync(int period, string userId = UserId)
    {
        await using var db = NewDb();
        return await new DashboardService(db, Options.Create(new ScoringOptions()), NullLogger<DashboardService>.Instance)
            .GetAsync(userId, period, Day);
    }

    private async Task AddAsync(params object[] entities)
    {
        await using var db = NewDb();
        db.AddRange(entities);
        await db.SaveChangesAsync();
    }

    private async Task ScoreAsync(params DateOnly[] dates)
    {
        await using var db = NewDb();
        var options = Options.Create(new ScoringOptions());
        var service = new SleepScoreService(db, new SleepScoreCalculator(options), options);
        foreach (var date in dates)
            await service.ComputeAndSaveAsync(UserId, date);
    }

    [Fact]
    public async Task Sans_nuit_le_tableau_de_bord_est_vide()
    {
        var dash = await GetAsync(7);

        Assert.Equal((0, null, null, null, 0, 0), (dash.TotalNights, dash.LastNightDate, dash.LatestScore, dash.LatestHabitScore,
            dash.Summary.Nights, dash.CreditBalance));
        Assert.Empty(dash.Nights);
        Assert.Equal((480, "Me coucher avant 23 h", 14), (dash.TargetSleepMinutes, dash.Goal, dash.RoutineWindowDays));
    }

    [Fact]
    public async Task Serie_et_defis_viennent_de_toutes_les_nuits_de_l_utilisateur()
    {
        // Série de 10 jours jusqu'à hier (plus longue que la période de 7 jours) ; nuits d'un autre utilisateur ignorées
        await AddAsync(Enumerable.Range(1, 10).Select(d => (object)Night(Day.AddDays(-d))).ToArray());
        var other = Night(Day);
        other.UserId = OtherUserId;
        await AddAsync(other);

        var dash = await GetAsync(7);

        Assert.Equal((10, 10, false), (dash.Streak.Current, dash.Streak.Best, dash.Streak.RecordedToday));
        Assert.True(dash.Challenges.Ready);
        // 6 nuits sur les 7 jours, toutes à 23:00 → 07:00 : coucher et lever réussis, week-end (samedi 10, dimanche 11) aussi
        Assert.Equal([(5, true), (5, true), (2, true)], dash.Challenges.Items.Select(i => (i.Progress, i.Completed)));
    }

    [Fact]
    public async Task La_periode_compte_les_jours_jusqu_a_aujourd_hui_inclus()
    {
        // Day, Day−6 : dans les 7 jours ; Day−7 : seulement dans les 30 jours
        await AddAsync(Night(Day), Night(Day.AddDays(-6)), Night(Day.AddDays(-7)));

        var week = await GetAsync(7);
        var month = await GetAsync(30);

        Assert.Equal([Day.AddDays(-6), Day], week.Nights.Select(n => n.Date));
        Assert.Equal(3, month.Summary.Nights);
        Assert.Equal((3, Day), (week.TotalNights, week.LastNightDate));
    }

    [Fact]
    public async Task La_tendance_aligne_les_habitudes_de_la_veille_et_preserve_les_jours_manquants()
    {
        var first = Day.AddDays(-6);
        var lastHabitDate = Day.AddDays(-1);
        await AddAsync(Night(first), Night(Day),
            new HabitEntry { UserId = UserId, Date = first.AddDays(-1), StressLevel = 1 },
            new HabitEntry { UserId = UserId, Date = lastHabitDate, StressLevel = 1 },
            new HabitEntry { UserId = OtherUserId, Date = first, StressLevel = 1 },
            new SleepScore { UserId = UserId, Date = first.AddDays(-1), HabitScore = 86 },
            new SleepScore { UserId = UserId, Date = lastHabitDate, HabitScore = 0 },
            new SleepScore { UserId = UserId, Date = first, TotalScore = 78, HabitScore = 99 },
            new SleepScore { UserId = OtherUserId, Date = first, HabitScore = 34 });

        var scores = (await GetAsync(7)).ScoreTrend;

        Assert.Equal(7, scores.Count);
        Assert.Equal((first, (int?)78, first.AddDays(-1), (int?)86),
            (scores[0].Date, scores[0].SleepScore, scores[0].HabitDate, scores[0].HabitScore));
        Assert.All(scores.Skip(1).Take(5), point =>
        {
            Assert.Null(point.SleepScore);
            Assert.Null(point.HabitScore);
        });
        Assert.Equal((Day, lastHabitDate, (int?)0), (scores[^1].Date, scores[^1].HabitDate, scores[^1].HabitScore));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(30)]
    [InlineData(90)]
    public async Task Periode_acceptee_conserve_ses_bornes_inclusives(int period)
    {
        var first = Day.AddDays(-(period - 1));
        await AddAsync(Night(first.AddDays(-1)), Night(first), Night(Day), Night(Day.AddDays(1)));

        var dash = await GetAsync(period);

        Assert.Equal(period, dash.Period);
        Assert.Equal(new[] { first, Day }, dash.Nights.Select(n => n.Date));
        Assert.Equal(2, dash.Summary.Nights);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(14)]
    [InlineData(int.MaxValue)]
    public async Task Periode_inconnue_utilise_sept_jours_meme_sans_controleur(int period)
    {
        await AddAsync(Night(Day.AddDays(-7)), Night(Day.AddDays(-6)), Night(Day));

        var dash = await GetAsync(period);

        Assert.Equal(7, dash.Period);
        Assert.Equal(new[] { Day.AddDays(-6), Day }, dash.Nights.Select(n => n.Date));
        Assert.Equal(2, dash.Summary.Nights);
    }

    [Fact]
    public async Task Moyennes_et_regularite_de_la_periode()
    {
        // Nuit 1 : 23:00 → 07:00, 0 min, 0 réveil → 480 min ; coucher 300 min depuis 18 h, lever 780
        // Nuit 2 : 00:00 → 07:00, 10 min, 2 réveils → 420 − 10 − 10 = 400 min ; coucher 360, lever 780
        var first = Night(Day.AddDays(-1), quality: 8);
        var second = Night(Day, bedtime: "00:00", sleepOnsetMinutes: 10, awakenings: 2, quality: 5);
        first.RecordedTimeZoneId = second.RecordedTimeZoneId = "America/Toronto";
        await AddAsync(first, second);

        var summary = (await GetAsync(7)).Summary;

        // Moyenne 440 ; objectif 480 → −40 ; qualité (8 + 5) / 2 = 6,5
        Assert.Equal((2, 440, -40, 6.5m), (summary.Nights, summary.AverageSleepMinutes, summary.AverageGapMinutes, summary.AverageQuality));
        // Coucher : moyenne 330, écart-type de population 30 ; lever : 780 et 0
        Assert.Equal((330, 30, 780, 0),
            (summary.BedtimeMeanMinutes, summary.BedtimeStdDevMinutes, summary.WakeTimeMeanMinutes, summary.WakeTimeStdDevMinutes));
        Assert.Null(summary.AverageScore);
    }

    [Fact]
    public async Task Dernier_score_avec_le_detail_de_la_qualite()
    {
        // 23:00 → 07:00, notes 7 / 6 : subjective 7 × 1,5 = 10,5 ; efficacité 100 % → 10 ; repos 6 × 0,5 = 3
        await AddAsync(Night(Day.AddDays(-1)), Night(Day, quality: 7, refreshment: 6));
        await ScoreAsync(Day.AddDays(-1), Day);

        var dash = await GetAsync(7);

        var latest = Assert.IsType<sleeptracker.DTOs.Dashboard.LatestScoreDto>(dash.LatestScore);
        Assert.Equal(Day, latest.Date);
        Assert.Equal(latest.DurationScore + latest.QualityScore + latest.RoutineScore, latest.TotalScore);
        Assert.Equal((10.5m, 10m, 3m), (latest.SubjectivePoints, latest.EfficiencyPoints, latest.RefreshmentPoints));
        Assert.Equal(latest.TotalScore, dash.Nights.Single(n => n.Date == Day).TotalScore);
        Assert.Equal((dash.Nights[0].TotalScore!.Value + latest.TotalScore + 1) / 2, dash.Summary.AverageScore);
    }

    [Fact]
    public async Task Score_d_habitudes_de_la_derniere_journee_qui_a_une_nuit()
    {
        // Habitudes à Day−1 (avec nuit, stress 4 → 94) et à Day (sans nuit : pas de score)
        await AddAsync(Night(Day.AddDays(-1)), Habit(Day.AddDays(-1), stress: 4), Habit(Day));
        await ScoreAsync(Day.AddDays(-1));

        Assert.Equal(new sleeptracker.DTOs.Dashboard.LatestHabitScoreDto(Day.AddDays(-1), 94), (await GetAsync(7)).LatestHabitScore);
    }

    [Fact]
    public async Task Solde_de_credits_de_la_derniere_transaction()
    {
        var at = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        await AddAsync(
            new CreditTransaction { UserId = UserId, Type = CreditTransactionType.FreeGrant, Amount = 10, Balance = 10, CreatedAt = at },
            new CreditTransaction { UserId = UserId, Type = CreditTransactionType.Spend, Amount = -1, Balance = 9, CreatedAt = at.AddDays(1) },
            new CreditTransaction { UserId = OtherUserId, Type = CreditTransactionType.FreeGrant, Amount = 10, Balance = 40, CreatedAt = at.AddDays(2) });

        Assert.Equal(9, (await GetAsync(7)).CreditBalance);
    }

    [Fact]
    public async Task Les_donnees_d_un_autre_utilisateur_ne_sont_jamais_comptees()
    {
        await AddAsync(Night(Day), OtherNight(Day), OtherNight(Day.AddDays(-1)));

        var dash = await GetAsync(7);

        Assert.Equal(1, dash.TotalNights);
        Assert.All(dash.Nights.Concat(dash.RecentNights), n => Assert.Equal(Day, n.Date));
        Assert.Equal(2, (await GetAsync(7, OtherUserId)).TotalNights);
    }

    [Fact]
    public async Task Dernieres_nuits_les_cinq_plus_recentes()
    {
        await AddAsync(Enumerable.Range(0, 8).Select(i => (object)Night(Day.AddDays(-i * 10))).ToArray());

        var recent = (await GetAsync(7)).RecentNights;

        Assert.Equal(Enumerable.Range(0, 5).Select(i => Day.AddDays(-i * 10)), recent.Select(n => n.Date));
    }

    private static SleepEntry OtherNight(DateOnly date)
    {
        var night = Night(date);
        night.UserId = OtherUserId;
        return night;
    }
}
