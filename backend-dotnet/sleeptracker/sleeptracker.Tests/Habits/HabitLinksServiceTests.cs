// HabitLinksService (évolution #55) : association journée D ↔ nuit D, fenêtre, isolement des utilisateurs,
// formulation sans IA traduite, repli quand l'IA échoue ou est absente, mise en cache. EF Core sur SQLite en mémoire.
using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Habits;
using sleeptracker.Models;
using sleeptracker.Services.Habits;
using sleeptracker.Services.Habits.Ai;
using sleeptracker.Services.Scoring;
using sleeptracker.Tests.Scoring;
using static sleeptracker.Tests.Scoring.TestData;

namespace sleeptracker.Tests.Habits;

public sealed class HabitLinksServiceTests : IDisposable
{
    private const string OtherUserId = "user-2";
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> _dbOptions;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly HabitLinksAiGate _gate = new();

    public HabitLinksServiceTests()
    {
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
        using var db = NewDb();
        db.Database.EnsureCreated();
        foreach (var id in new[] { UserId, OtherUserId })
            db.Users.Add(new AppUser
            {
                Id = id, UserName = id, Email = $"{id}@test", Timezone = "UTC", TargetSleepHours = 8, Goal = "Test",
                DateOfBirth = new DateOnly(2000, 1, 1)
            });
        db.SaveChanges();
    }

    public void Dispose()
    {
        _cache.Dispose();
        _connection.Dispose();
    }

    private ApplicationDbContext NewDb() => new SqliteApplicationDbContext(_dbOptions);

    internal static IStringLocalizer<SharedResource> Localizer() =>
        new StringLocalizer<SharedResource>(new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions { ResourcesPath = "Resources" }), NullLoggerFactory.Instance));

    private HabitLinksService Service(ApplicationDbContext db, IHabitLinksWriter writer) =>
        new(db, Options.Create(new ScoringOptions()), writer, _cache, _gate, Localizer(), NullLogger<HabitLinksService>.Instance);

    /// <summary>Journée d'habitudes et score de la nuit qui suit (datée du lendemain, HabitNight).</summary>
    private async Task AddDayAsync(DateOnly date, int score, int alcohol = 0, string userId = UserId, bool withScore = true)
    {
        await using var db = NewDb();
        var habit = Habit(date, alcohol: alcohol, exercise: 0);
        habit.UserId = userId;
        habit.Notes = "Note privée à ne jamais transmettre";
        db.HabitEntries.Add(habit);
        if (withScore)
            db.SleepScores.Add(new SleepScore
            {
                UserId = userId, Date = date.AddDays(1), DurationScore = Math.Min(40, score), QualityScore = Math.Clamp(score - 40, 0, 30),
                RoutineScore = Math.Max(0, score - 70),
                TotalScore = score, HabitScore = 80, ComponentsJson = "{}"
            });
        await db.SaveChangesAsync();
    }

    /// <summary>5 jours avec alcool (score 60) et 5 sans (score 80), avant <see cref="TestData.Day"/>.</summary>
    private async Task AddComparableAsync(string userId = UserId)
    {
        for (var d = 1; d <= 10; d++)
            await AddDayAsync(Day.AddDays(-d), d <= 5 ? 70 : 90, alcohol: d <= 5 ? 2 : 0, userId: userId);
    }

    [Fact]
    public async Task Associe_la_journee_a_la_nuit_qui_suit_dans_la_fenetre()
    {
        await AddComparableAsync();
        // Ignorés : journée sans nuit notée, journée dont la nuit sort de la fenêtre (90 nuits), journée d'aujourd'hui
        // (sa nuit n'est pas encore passée), journée d'un autre utilisateur
        await AddDayAsync(Day.AddDays(-20), 10, alcohol: 3, withScore: false);
        await AddDayAsync(Day.AddDays(-91), 10, alcohol: 3);
        await AddDayAsync(Day, 10, alcohol: 3);
        await AddDayAsync(Day.AddDays(-12), 10, alcohol: 3, userId: OtherUserId);
        // Score rangé à la même date que la journée, sans nuit le lendemain : ne compte pas
        await using (var seed = NewDb())
        {
            var sameDay = Habit(Day.AddDays(-30), alcohol: 3, exercise: 0);
            sameDay.UserId = UserId;
            seed.HabitEntries.Add(sameDay);
            seed.SleepScores.Add(new SleepScore
            {
                UserId = UserId, Date = Day.AddDays(-30), DurationScore = 10, QualityScore = 0, RoutineScore = 0,
                TotalScore = 10, HabitScore = 80, ComponentsJson = "{}"
            });
            await seed.SaveChangesAsync();
        }

        await using var db = NewDb();
        var links = await Service(db, new FakeWriter()).GetAsync(UserId, Day);
        var alcohol = links.Habits.Single(h => h.Key == "alcohol");

        Assert.Equal(10, links.PairedNights);
        Assert.Equal((5, 5), (alcohol.NightsWith, alcohol.NightsWithout));
        Assert.Equal((70m, 90m, -20m), (alcohol.AverageWith!.Value, alcohol.AverageWithout!.Value, alcohol.Difference!.Value));
        Assert.Equal(HabitLinkStatus.Lower, alcohol.Status);
        Assert.Equal("alcohol", links.Habits[0].Key);
    }

    [Fact]
    public async Task Plage_commencant_a_la_premiere_date_representable_ne_plante_pas()
    {
        await AddComparableAsync();
        await using var db = NewDb();

        var pairs = await HabitLinksService.LoadPairsAsync(db, UserId, DateOnly.MinValue, Day, CancellationToken.None);

        Assert.Equal(10, pairs.Count);
    }

    [Fact]
    public async Task Sans_habitude_comparable_aucune_formulation_et_aucun_appel_a_l_ia()
    {
        await AddDayAsync(Day, 80, alcohol: 1);
        var writer = new FakeWriter();
        await using var db = NewDb();
        var service = Service(db, writer);

        Assert.Null(service.FallbackText(await service.GetAsync(UserId, Day)));
        Assert.Null(await service.GetNarrativeAsync(UserId, Day));
        Assert.Equal(0, writer.Calls);
    }

    [Theory]
    [InlineData("fr", "Après les jours marqués « Alcool (1 verre ou plus) », votre Score de sommeil moyen est de 70,0/100, soit 20 points de moins qu’après les autres jours (90,0/100).")]
    [InlineData("en", "After days marked “Alcohol (1 drink or more)”, your average Sleep Score is 70.0/100, 20 points lower than after other days (90.0/100).")]
    [InlineData("es", "Después de los días marcados «Alcohol (1 bebida o más)», su puntuación de sueño media es de 70,0/100, 20 puntos menos que después de los demás días (90,0/100).")]
    public async Task Texte_sans_ia_traduit_avec_les_chiffres_calcules(string culture, string expected)
    {
        await AddComparableAsync();
        var previous = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            await using var db = NewDb();
            var service = Service(db, new UnavailableHabitLinksWriter());
            var narrative = await service.GetNarrativeAsync(UserId, Day);

            Assert.False(service.CanFormulate);
            Assert.Equal(new HabitLinksNarrativeDto(expected, HabitLinksNarrativeDto.Fallback), narrative);
        }
        finally { (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = previous; }
    }

    [Fact]
    public async Task Formulation_ia_mise_en_cache_tant_que_les_chiffres_ne_changent_pas()
    {
        await AddComparableAsync();
        var writer = new FakeWriter();

        for (var i = 0; i < 2; i++)
        {
            await using var db = NewDb();
            Assert.Equal(new HabitLinksNarrativeDto("Formulation IA.", HabitLinksNarrativeDto.Ai),
                await Service(db, writer).GetNarrativeAsync(UserId, Day));
        }
        Assert.Equal(1, writer.Calls);
        // Le rédacteur n'a reçu que des chiffres agrégés : jamais les notes ni l'identifiant
        Assert.Equal(10, writer.Received!.PairedNights);

        // Nouvelle journée comparable : les chiffres changent, nouvelle formulation
        await AddDayAsync(Day.AddDays(-11), 90);
        await using (var db = NewDb())
            await Service(db, writer).GetNarrativeAsync(UserId, Day);
        Assert.Equal(2, writer.Calls);
    }

    [Fact]
    public async Task Echec_de_l_ia_texte_sans_ia_garde_et_pas_de_nouvel_appel_immediat()
    {
        await AddComparableAsync();
        var writer = new FakeWriter { Fails = true };

        for (var i = 0; i < 2; i++)
        {
            await using var db = NewDb();
            var narrative = await Service(db, writer).GetNarrativeAsync(UserId, Day);
            Assert.Equal(HabitLinksNarrativeDto.Fallback, narrative!.Source);
            Assert.Contains(HabitLinksText.Score(70m) + "/100", narrative.Text);
        }
        Assert.Equal(1, writer.Calls);
    }

    [Fact]
    public async Task Modele_occupe_texte_sans_ia_tout_de_suite_sans_cache()
    {
        await AddComparableAsync();
        var writer = new FakeWriter();
        await _gate.Semaphore.WaitAsync();
        try
        {
            await using var db = NewDb();
            var narrative = await Service(db, writer).GetNarrativeAsync(UserId, Day);
            Assert.Equal(HabitLinksNarrativeDto.Fallback, narrative!.Source);
            Assert.Equal(0, writer.Calls);
        }
        finally { _gate.Semaphore.Release(); }

        // Le modèle libéré, la formulation IA est demandée (le repli n'a pas été mis en cache)
        await using (var db = NewDb())
            Assert.Equal(HabitLinksNarrativeDto.Ai, (await Service(db, writer).GetNarrativeAsync(UserId, Day))!.Source);
        Assert.Equal(1, writer.Calls);
    }

    [Fact]
    public async Task Annulation_par_l_appelant_propagee_sans_repli()
    {
        await AddComparableAsync();
        using var cancellation = new CancellationTokenSource();
        var writer = new FakeWriter { OnWrite = cancellation.Cancel };
        await using var db = NewDb();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Service(db, writer).GetNarrativeAsync(UserId, Day, cancellation.Token));
    }

    [Fact]
    public async Task Texte_de_demonstration_marque_comme_tel()
    {
        await AddComparableAsync();
        await using var db = NewDb();
        var narrative = await Service(db, new DemoHabitLinksWriter(Localizer())).GetNarrativeAsync(UserId, Day);
        Assert.Equal(HabitLinksNarrativeDto.Demo, narrative!.Source);
    }

    private sealed class FakeWriter : IHabitLinksWriter
    {
        public int Calls { get; private set; }
        public bool Fails { get; init; }
        public Action? OnWrite { get; init; }
        public HabitLinksDto? Received { get; private set; }
        public bool IsAvailable => true;
        public string Source => HabitLinksNarrativeDto.Ai;

        public Task<string> WriteAsync(HabitLinksDto links, CancellationToken cancellationToken = default)
        {
            Calls++;
            Received = links;
            OnWrite?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            if (Fails) throw new TimeoutException("Délai de rédaction IA dépassé.");
            return Task.FromResult("Formulation IA.");
        }
    }
}
