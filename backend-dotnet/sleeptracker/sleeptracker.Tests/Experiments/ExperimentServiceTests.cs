// ExperimentService (évolution #56) : lancement, arrêt, fin, comparaison avant / pendant, nuits insuffisantes,
// consigne suivie d'après les habitudes, isolement entre utilisateurs. EF Core sur SQLite en mémoire.
// Day = 15 janvier 2026 ; une expérience lancée ce jour couvre les nuits du 16 au 22, la référence va du 2 au 15.
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.Data;
using sleeptracker.DTOs.Experiments;
using sleeptracker.Models;
using sleeptracker.Services.Experiments;
using sleeptracker.Tests.Scoring;
using static sleeptracker.Tests.Scoring.TestData;

namespace sleeptracker.Tests.Experiments;

public sealed class ExperimentServiceTests : IDisposable
{
    private const string OtherUserId = "user-2";
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> _dbOptions;

    public ExperimentServiceTests()
    {
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;

        using var db = NewDb();
        db.Database.EnsureCreated();
        foreach (var id in new[] { UserId, OtherUserId })
        {
            db.Users.Add(new AppUser
            {
                Id = id, UserName = id, Email = $"{id}@test", Timezone = "UTC",
                TargetSleepHours = 8, Goal = "", DateOfBirth = new DateOnly(2000, 1, 1)
            });
        }
        db.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    private ApplicationDbContext NewDb() => new SqliteApplicationDbContext(_dbOptions);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 15, 20, 0, 0, TimeSpan.Zero);
    }

    private async Task<T> WithServiceAsync<T>(Func<ExperimentService, Task<T>> action)
    {
        await using var db = NewDb();
        return await action(new ExperimentService(db, new FixedTime(), NullLogger<ExperimentService>.Instance));
    }

    private Task<ExperimentsDto> GetAsync(DateOnly today, string userId = UserId) =>
        WithServiceAsync(s => s.GetAsync(userId, today));

    private Task<ExperimentStartResult> StartAsync(string? key, DateOnly today, string userId = UserId) =>
        WithServiceAsync(s => s.StartAsync(userId, key, today));

    // Arrête l'expérience « affichée » : par défaut, celle lancée le jour Day avec la clé donnée
    private Task<bool> StopAsync(DateOnly today, string userId = UserId, string key = "no-screens", DateOnly? startDate = null) =>
        WithServiceAsync(s => s.StopAsync(userId, key, startDate ?? Day, today));

    // Score total seulement : la comparaison ne lit que SleepScores.TotalScore
    private async Task ScoresAsync(string userId, params (DateOnly Date, int Total)[] scores)
    {
        await using var db = NewDb();
        db.SleepScores.AddRange(scores.Select(s => new SleepScore
        {
            UserId = userId, Date = s.Date, TotalScore = s.Total, DurationScore = 30, QualityScore = 20,
            RoutineScore = 20, ComponentsJson = "{}"
        }));
        await db.SaveChangesAsync();
    }

    private async Task HabitsAsync(params HabitEntry[] habits)
    {
        await using var db = NewDb();
        db.HabitEntries.AddRange(habits);
        await db.SaveChangesAsync();
    }

    private static HabitEntry Habit(DateOnly date, int screenMinutes) => new()
    {
        UserId = UserId, Date = date, ScreenMinutesBeforeBed = screenMinutes, StressLevel = 3
    };

    [Fact]
    public async Task Sans_experience_le_catalogue_est_propose()
    {
        var dto = await GetAsync(Day);

        Assert.Null(dto.Current);
        Assert.Equal(["no-screens", "no-late-caffeine", "no-alcohol", "daily-exercise"], dto.Catalog.Select(c => c.Key));
        Assert.All(dto.Catalog, c => Assert.Equal(7, c.DurationNights));
        Assert.Equal((3, 14), (dto.MinimumNights, dto.ReferenceDays));
    }

    [Fact]
    public async Task Une_cle_inconnue_est_refusee()
    {
        Assert.Equal(ExperimentStartResult.UnknownExperiment, await StartAsync("dormir-debout", Day));
        Assert.Equal(ExperimentStartResult.UnknownExperiment, await StartAsync(null, Day));
        Assert.Null((await GetAsync(Day)).Current);
    }

    [Fact]
    public async Task Le_jour_du_lancement_l_experience_commence_la_nuit_suivante()
    {
        Assert.Equal(ExperimentStartResult.Started, await StartAsync("no-screens", Day));

        var current = (await GetAsync(Day)).Current!;

        Assert.Equal(("no-screens", ExperimentStatus.InProgress, 0), (current.Key, current.Status, current.NightsElapsed));
        Assert.Equal((Day.AddDays(1), Day.AddDays(7)), (current.FirstNight, current.LastNight));
        Assert.Equal((Day.AddDays(-13), Day), (current.Before.From, current.Before.To));
        // Période « pendant » encore vide : du 16 au 15
        Assert.True(current.During.To < current.During.From);
        Assert.Equal((0, (int?)null, (int?)null), (current.During.Nights, current.During.AverageScore, current.Difference));
    }

    [Fact]
    public async Task Une_seule_experience_a_la_fois()
    {
        await StartAsync("no-screens", Day);

        Assert.Equal(ExperimentStartResult.AlreadyRunning, await StartAsync("no-alcohol", Day.AddDays(2)));
        Assert.Equal("no-screens", (await GetAsync(Day.AddDays(2))).Current!.Key);
    }

    [Fact]
    public async Task La_comparaison_porte_sur_les_moyennes_avant_et_pendant()
    {
        // Avant (2 au 15 janvier) : 60, 70, 80 → 70 ; le 1er janvier est hors de la référence
        // Pendant (16 au 18 janvier, aujourd'hui = 18) : 75, 80, 76 → 77 ; écart +7
        await ScoresAsync(UserId,
            (Day.AddDays(-14), 10), (Day.AddDays(-13), 60), (Day.AddDays(-5), 70), (Day, 80),
            (Day.AddDays(1), 75), (Day.AddDays(2), 80), (Day.AddDays(3), 76), (Day.AddDays(4), 99));
        await StartAsync("no-screens", Day);

        var current = (await GetAsync(Day.AddDays(3))).Current!;

        Assert.Equal((ExperimentStatus.InProgress, 3), (current.Status, current.NightsElapsed));
        Assert.Equal((3, (int?)70), (current.Before.Nights, current.Before.AverageScore));
        // La nuit du 19 (date future par rapport à aujourd'hui) n'est pas comptée
        Assert.Equal((3, (int?)77, Day.AddDays(3)), (current.During.Nights, current.During.AverageScore, current.During.To));
        Assert.Equal(7, current.Difference);
    }

    [Fact]
    public async Task Pas_d_ecart_sans_assez_de_nuits_d_un_cote()
    {
        // Deux nuits notées seulement avant le lancement (minimum : 3)
        await ScoresAsync(UserId, (Day.AddDays(-1), 70), (Day, 72),
            (Day.AddDays(1), 80), (Day.AddDays(2), 80), (Day.AddDays(3), 80));
        await StartAsync("no-screens", Day);

        var current = (await GetAsync(Day.AddDays(3))).Current!;

        Assert.Equal((2, (int?)71), (current.Before.Nights, current.Before.AverageScore));
        Assert.Equal((3, (int?)80), (current.During.Nights, current.During.AverageScore));
        Assert.Null(current.Difference);
    }

    [Fact]
    public async Task Apres_la_derniere_nuit_l_experience_est_terminee_et_une_autre_peut_commencer()
    {
        await StartAsync("no-screens", Day);
        await ScoresAsync(UserId, (Day.AddDays(7), 90), (Day.AddDays(8), 10));

        var current = (await GetAsync(Day.AddDays(9))).Current!;

        Assert.Equal((ExperimentStatus.Completed, 7), (current.Status, current.NightsElapsed));
        // Seules les 7 nuits prévues comptent : la nuit du 23 est exclue
        Assert.Equal((1, (int?)90), (current.During.Nights, current.During.AverageScore));
        Assert.False(await StopAsync(Day.AddDays(9)));

        Assert.Equal(ExperimentStartResult.Started, await StartAsync("no-alcohol", Day.AddDays(9)));
        // Le lancement suivant le même jour est refusé : l'expérience vient d'être remplacée
        Assert.Equal(ExperimentStartResult.AlreadyRunning, await StartAsync("no-screens", Day.AddDays(9)));
        var next = (await GetAsync(Day.AddDays(9))).Current!;
        Assert.Equal(("no-alcohol", Day.AddDays(9), ExperimentStatus.InProgress), (next.Key, next.StartDate, next.Status));
    }

    [Fact]
    public async Task L_arret_fige_la_periode_et_permet_d_en_commencer_une_autre()
    {
        await ScoresAsync(UserId, (Day.AddDays(1), 70), (Day.AddDays(2), 74), (Day.AddDays(3), 99));
        await StartAsync("no-screens", Day);

        Assert.True(await StopAsync(Day.AddDays(2)));
        Assert.False(await StopAsync(Day.AddDays(2)));

        var current = (await GetAsync(Day.AddDays(5))).Current!;
        Assert.Equal((ExperimentStatus.Stopped, Day.AddDays(2), 2), (current.Status, current.StoppedOn, current.NightsElapsed));
        Assert.Equal((2, (int?)72, Day.AddDays(2)), (current.During.Nights, current.During.AverageScore, current.During.To));

        Assert.Equal(ExperimentStartResult.Started, await StartAsync("daily-exercise", Day.AddDays(5)));
    }

    [Fact]
    public async Task L_arret_ne_touche_que_l_experience_affichee()
    {
        // Un autre onglet a arrêté « no-screens » puis lancé « no-alcohol » : l'ancienne carte ne peut pas arrêter la nouvelle
        await StartAsync("no-screens", Day);
        Assert.True(await StopAsync(Day));
        await StartAsync("no-alcohol", Day);

        Assert.False(await StopAsync(Day.AddDays(1), key: "no-screens"));
        Assert.False(await StopAsync(Day.AddDays(1), key: "no-alcohol", startDate: Day.AddDays(-1)));
        Assert.Equal(ExperimentStatus.InProgress, (await GetAsync(Day.AddDays(1))).Current!.Status);

        Assert.True(await StopAsync(Day.AddDays(1), key: "no-alcohol"));
    }

    [Fact]
    public async Task Les_habitudes_disent_si_la_consigne_a_ete_suivie()
    {
        await StartAsync("no-screens", Day);
        // Nuits écoulées : Day+1 à Day+3, chacune précédée de la journée de la veille (HabitNight). Consigne du soir
        // (écrans avant le coucher) : le soir du lancement compte. Day, Day+1 et Day+2 : 45, 0, 45 min → 1 sur 3.
        // Ignorés : la veille du lancement et aujourd'hui (nuit pas encore passée).
        await HabitsAsync(Habit(Day.AddDays(-1), 0), Habit(Day, 45), Habit(Day.AddDays(1), 0), Habit(Day.AddDays(2), 45),
            Habit(Day.AddDays(3), 0));

        var current = (await GetAsync(Day.AddDays(3))).Current!;

        Assert.Equal((3, 1), (current.HabitDays, current.HabitDaysFollowed));
    }

    [Fact]
    public async Task Une_consigne_sur_toute_la_journee_exclut_la_nuit_qui_suit_le_lancement()
    {
        await StartAsync("no-alcohol", Day);
        // Le verre du midi et la nuit suivante ne comptent pas. Les deux journées suivantes sont sans alcool.
        await HabitsAsync(Alcohol(Day, 1), Alcohol(Day.AddDays(1), 0), Alcohol(Day.AddDays(2), 0));
        await ScoresAsync(UserId, (Day, 70), (Day.AddDays(1), 10), (Day.AddDays(2), 80), (Day.AddDays(3), 90),
            (Day.AddDays(8), 75));

        var waiting = (await GetAsync(Day.AddDays(1))).Current!;
        Assert.Equal((0, 0), (waiting.NightsElapsed, waiting.During.Nights));

        var current = (await GetAsync(Day.AddDays(3))).Current!;
        Assert.Equal((Day.AddDays(2), Day.AddDays(8)), (current.FirstNight, current.LastNight));
        Assert.Equal((1, (int?)70), (current.Before.Nights, current.Before.AverageScore));
        Assert.Equal((2, 2, (int?)85), (current.NightsElapsed, current.During.Nights, current.During.AverageScore));
        Assert.Equal((2, 2), (current.HabitDays, current.HabitDaysFollowed));

        Assert.Equal(ExperimentStatus.InProgress, (await GetAsync(Day.AddDays(7))).Current!.Status);
        var completed = (await GetAsync(Day.AddDays(8))).Current!;
        Assert.Equal((ExperimentStatus.Completed, 7, 3), (completed.Status, completed.NightsElapsed, completed.During.Nights));
    }

    private static HabitEntry Alcohol(DateOnly date, int drinks) => new()
    {
        UserId = UserId, Date = date, AlcoholDrinks = drinks, StressLevel = 3
    };

    [Theory]
    [InlineData("no-late-caffeine", true)]
    [InlineData("no-alcohol", false)]
    [InlineData("daily-exercise", false)]
    public void Regles_du_catalogue(string key, bool followed)
    {
        // Caféine à 14 h pile (permise), un verre d'alcool, 20 min d'activité
        var day = new HabitEntry { CaffeineLastTime = new TimeOnly(14, 0), AlcoholDrinks = 1, ExerciseMinutes = 20 };

        Assert.Equal(followed, ExperimentCatalog.Find(key)!.IsFollowed(day));
        Assert.False(ExperimentCatalog.Find("no-late-caffeine")!.IsFollowed(new HabitEntry { CaffeineLastTime = new TimeOnly(14, 1) }));
    }

    [Fact]
    public async Task Chaque_utilisateur_a_ses_experiences_et_ses_scores()
    {
        await ScoresAsync(OtherUserId, (Day, 10), (Day.AddDays(-1), 10), (Day.AddDays(-2), 10));
        await StartAsync("no-screens", Day, OtherUserId);

        Assert.Null((await GetAsync(Day)).Current);
        Assert.False(await StopAsync(Day));
        Assert.Equal(ExperimentStatus.InProgress, (await GetAsync(Day, OtherUserId)).Current!.Status);
        Assert.Equal(ExperimentStartResult.Started, await StartAsync("no-alcohol", Day));

        var mine = (await GetAsync(Day)).Current!;
        Assert.Equal(("no-alcohol", 0), (mine.Key, mine.Before.Nights));
    }

    [Fact]
    public async Task Changement_de_fuseau_avant_StartDate_garde_la_reference_et_borne_l_arret()
    {
        // Utilisateur qui lance l'expérience le jour Day puis change de fuseau vers l'ouest (today = Day - 1)
        await ScoresAsync(UserId, (Day.AddDays(-2), 60), (Day.AddDays(-1), 70), (Day, 80));
        await StartAsync("no-screens", Day);

        var current = (await GetAsync(Day.AddDays(-1))).Current!;
        Assert.Equal((3, (int?)70), (current.Before.Nights, current.Before.AverageScore));
        Assert.Equal((0, 0), (current.NightsElapsed, current.During.Nights));
        Assert.True(current.During.To < current.During.From);

        Assert.True(await StopAsync(Day.AddDays(-1)));
        var stopped = (await GetAsync(Day.AddDays(-1))).Current!;
        Assert.Equal((ExperimentStatus.Stopped, Day), (stopped.Status, stopped.StoppedOn));
        Assert.Equal((3, (int?)70), (stopped.Before.Nights, stopped.Before.AverageScore));
    }

    [Fact]
    public void Le_modele_et_les_migrations_sont_synchronises()
    {
        // EF Core 10 lève PendingModelChangesWarning au MigrateAsync() si le snapshot du dernier Designer diverge du modèle
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=localhost;Database=SleepTrackModelCheck;Trusted_Connection=False")
            .Options;
        using var db = new ApplicationDbContext(options);

        Assert.False(db.Database.HasPendingModelChanges());
    }
}
