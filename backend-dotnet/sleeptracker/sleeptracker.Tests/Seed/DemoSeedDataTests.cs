using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using sleeptracker.DTOs.Experiments;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Sleep;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Experiments;
using sleeptracker.Services.Habits;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Scoring;
using sleeptracker.Services.Validation;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Seed;

public sealed class DemoSeedDataTests
{
    private sealed class FixedTime(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class Harness : IDisposable
    {
        private readonly SqliteConnection connection = new("DataSource=:memory:");
        public ServiceProvider Provider { get; }

        public Harness(DateTimeOffset utcNow)
        {
            connection.Open();
            var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddScoped<ApplicationDbContext>(_ => new SqliteApplicationDbContext(options));
            services.AddSingleton<TimeProvider>(new FixedTime(utcNow));
            services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            services.AddSingleton(Options.Create(new ScoringOptions()));
            services.AddSingleton<ISleepScoreCalculator, SleepScoreCalculator>();
            services.AddScoped<ISleepScoreService, SleepScoreService>();
            services.AddScoped<IUserClock, UserClock>();
            services.AddScoped<IDashboardService, DashboardService>();
            services.AddScoped<IExperimentService, ExperimentService>();
            services.AddScoped<ReferralService>();
            services.AddScoped<ICreditService, CreditService>();
            services.AddIdentityCore<AppUser>(o => { o.User.RequireUniqueEmail = true; o.Password.RequiredLength = 8; })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
            Provider = services.BuildServiceProvider();

            using var scope = Provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Database.EnsureCreated();
            db.Roles.Add(new IdentityRole(RegistrationRules.UserRole) { NormalizedName = "USER" });
            db.SaveChanges();
        }

        public async Task<AppUser> CreateDemoUserAsync()
        {
            using var scope = Provider.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var demo = new AppUser
            {
                UserName = DatabaseSeeder.DemoEmail,
                Email = DatabaseSeeder.DemoEmail,
                EmailConfirmed = true,
                DateOfBirth = new DateOnly(2000, 1, 1),
                Timezone = "America/Toronto",
                TargetSleepHours = 8,
                Goal = "Améliorer la régularité du sommeil",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                Status = AccountStatus.Active
            };
            var created = await users.CreateAsync(demo, DatabaseSeeder.DemoPassword);
            Assert.True(created.Succeeded);
            await users.AddToRoleAsync(demo, RegistrationRules.UserRole);
            await DemoCredits.SeedAsync(db, demo.Id, scope.ServiceProvider.GetRequiredService<TimeProvider>());
            return demo;
        }

        public void Dispose()
        {
            Provider.Dispose();
            connection.Dispose();
        }
    }

    [Theory]
    [InlineData(2026, 12, 7)]  // Lundi
    [InlineData(2026, 12, 8)]  // Mardi
    [InlineData(2026, 12, 9)]  // Mercredi
    [InlineData(2026, 12, 10)] // Jeudi
    [InlineData(2026, 12, 11)] // Vendredi
    [InlineData(2026, 12, 12)] // Samedi
    [InlineData(2026, 12, 13)] // Dimanche
    public async Task DemoSleepData_alimente_sept_jours_series_regularite_irregularites_habitudes_et_experience(
        int year, int month, int day)
    {
        var utcNow = new DateTimeOffset(year, month, day, 15, 0, 0, TimeSpan.Zero);
        using var harness = new Harness(utcNow);
        var demo = await harness.CreateDemoUserAsync();

        using (var scope = harness.Provider.CreateScope())
            await DemoSleepData.SeedAsync(scope.ServiceProvider, demo);

        using var verify = harness.Provider.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clock = verify.ServiceProvider.GetRequiredService<IUserClock>();
        var dashboard = verify.ServiceProvider.GetRequiredService<IDashboardService>();
        var experiments = verify.ServiceProvider.GetRequiredService<IExperimentService>();
        var scoring = verify.ServiceProvider.GetRequiredService<IOptions<ScoringOptions>>().Value;

        var today = await clock.GetTodayAsync(demo.Id);
        var dash7 = await dashboard.GetAsync(demo.Id, 7, today);
        var dash30 = await dashboard.GetAsync(demo.Id, 30, today);

        // 6 nuits sur les 7 derniers jours (aujourd'hui laissé libre pour la démo de saisie)
        Assert.Equal(6, dash7.Nights.Count);
        Assert.Equal(6, dash7.Summary.Nights);
        Assert.False(await db.SleepEntries.AnyAsync(e => e.UserId == demo.Id && e.Date == today));
        Assert.False(await db.HabitEntries.AnyAsync(h => h.UserId == demo.Id && h.Date == today));
        Assert.All(dash7.ScoreTrend.Where(point => point.Date < today), point =>
        {
            Assert.NotNull(point.SleepScore);
            Assert.NotNull(point.HabitScore);
        });
        Assert.True(await db.HabitEntries.AnyAsync(h => h.UserId == demo.Id && h.Date == today.AddDays(-1)));
        Assert.True(dash30.Nights.Count >= 25);

        // Série en cours (10 j jusqu'à hier) distincte du record antérieur (14 j)
        Assert.Equal(10, dash7.Streak.Current);
        Assert.Equal(14, dash7.Streak.Best);
        Assert.False(dash7.Streak.RecordedToday);

        // Irrégularités visibles et défis de régularité prêts
        Assert.True(dash7.Summary.BedtimeStdDevMinutes >= 20);
        Assert.True(dash7.Summary.WakeTimeStdDevMinutes >= 15);
        Assert.True(dash7.Challenges.Ready);
        var bedtimeChallenge = dash7.Challenges.Items.Single(c => c.Key == RegularityChallenges.BedtimeKey);
        var wakeChallenge = dash7.Challenges.Items.Single(c => c.Key == RegularityChallenges.WakeTimeKey);
        var weekendChallenge = dash7.Challenges.Items.Single(c => c.Key == RegularityChallenges.WeekendKey);
        Assert.True(bedtimeChallenge.Completed);
        Assert.True(wakeChallenge.Completed);
        Assert.False(weekendChallenge.Completed);

        // Tous les 6 liens habitudes → score disposent d'assez de nuits (≥ 5 de chaque côté)
        var pairs = await HabitLinksService.LoadPairsAsync(db, demo.Id, HabitScoreLinks.WindowStart(today), today, default);
        var links = HabitScoreLinks.Compute(pairs, scoring.Habits, today);
        Assert.All(links.Habits, link => Assert.NotEqual(HabitLinkStatus.Insufficient, link.Status));
        Assert.Equal(HabitLinkStatus.Higher, links.Habits.Single(h => h.Key == HabitScoreLinks.Exercise).Status);
        Assert.Equal(HabitLinkStatus.Lower, links.Habits.Single(h => h.Key == HabitScoreLinks.LateCaffeine).Status);
        Assert.Equal(HabitLinkStatus.Lower, links.Habits.Single(h => h.Key == HabitScoreLinks.Alcohol).Status);
        Assert.Equal(HabitLinkStatus.Lower, links.Habits.Single(h => h.Key == HabitScoreLinks.Screens).Status);
        Assert.Equal(HabitLinkStatus.Lower, links.Habits.Single(h => h.Key == HabitScoreLinks.HighStress).Status);
        Assert.Equal(HabitLinkStatus.Lower, links.Habits.Single(h => h.Key == HabitScoreLinks.LongNap).Status);

        // Expérience personnelle en cours avec comparaison calculée
        var exp = await experiments.GetAsync(demo.Id, today);
        Assert.NotNull(exp.Current);
        Assert.Equal("no-screens", exp.Current.Key);
        Assert.Equal(ExperimentStatus.InProgress, exp.Current.Status);
        Assert.Equal(5, exp.Current.NightsElapsed);
        Assert.NotNull(exp.Current.Difference);

        // Toutes les saisies respectent les validateurs métier
        var nights = await db.SleepEntries.AsNoTracking().Where(e => e.UserId == demo.Id).ToListAsync();
        foreach (var n in nights)
        {
            var errors = SleepEntryValidator.Validate(
                new SaveSleepEntryCommand(n.Id, n.Date, n.Bedtime, n.WakeTime, n.SleepOnsetMinutes, n.Awakenings,
                    n.QualityRating, n.RefreshmentRating, n.Notes),
                today);
            Assert.Empty(errors);
        }

        var habits = await db.HabitEntries.AsNoTracking().Where(h => h.UserId == demo.Id).ToListAsync();
        foreach (var h in habits)
        {
            var errors = HabitEntryValidator.Validate(
                new SaveHabitEntryCommand(h.Id, h.Date, h.CaffeineLastTime, h.AlcoholDrinks, h.ScreenMinutesBeforeBed,
                    h.ExerciseMinutes, h.StressLevel, h.NapMinutes, h.Notes),
                today);
            Assert.Empty(errors);
        }
    }

    [Fact]
    public async Task DemoSleepData_et_DemoReferral_sont_idempotents_et_preservent_les_saisies_existantes()
    {
        var utcNow = new DateTimeOffset(2026, 12, 8, 15, 0, 0, TimeSpan.Zero);
        using var harness = new Harness(utcNow);
        var demo = await harness.CreateDemoUserAsync();

        // Simule une nuit et une habitude déjà saisies manuellement la veille avant le redémarrage
        using (var prep = harness.Provider.CreateScope())
        {
            var db = prep.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var clock = prep.ServiceProvider.GetRequiredService<IUserClock>();
            var yesterday = (await clock.GetTodayAsync(demo.Id)).AddDays(-1);
            db.SleepEntries.Add(new SleepEntry
            {
                UserId = demo.Id,
                Date = yesterday,
                RecordedTimeZoneId = "America/Toronto",
                Bedtime = new TimeOnly(22, 30),
                WakeTime = new TimeOnly(6, 30),
                SleepOnsetMinutes = 10,
                Awakenings = 0,
                QualityRating = 9,
                RefreshmentRating = 9,
                Notes = "Saisie manuelle existante",
                CreatedAt = utcNow.UtcDateTime.AddDays(-1)
            });
            db.HabitEntries.Add(new HabitEntry
            {
                UserId = demo.Id,
                Date = yesterday,
                RecordedTimeZoneId = "America/Toronto",
                CaffeineLastTime = new TimeOnly(10, 0),
                AlcoholDrinks = 0,
                ScreenMinutesBeforeBed = 0,
                ExerciseMinutes = 40,
                StressLevel = 2,
                NapMinutes = 0,
                Notes = "Habitude manuelle existante"
            });
            await db.SaveChangesAsync();
        }

        // Deux exécutions successives : aucun doublon, saisie manuelle préservée, parrainage récompensé une seule fois
        for (var run = 0; run < 2; run++)
        {
            using var scope = harness.Provider.CreateScope();
            await DemoSleepData.SeedAsync(scope.ServiceProvider, demo);
            await DemoReferral.SeedAsync(scope.ServiceProvider, demo);
        }

        using var verify = harness.Provider.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var verifyClock = verify.ServiceProvider.GetRequiredService<IUserClock>();
        var credits = verify.ServiceProvider.GetRequiredService<ICreditService>();
        var todayVerify = await verifyClock.GetTodayAsync(demo.Id);
        var yesterdayVerify = todayVerify.AddDays(-1);

        var keptNight = await verifyDb.SleepEntries.SingleAsync(e => e.UserId == demo.Id && e.Date == yesterdayVerify);
        Assert.Equal("Saisie manuelle existante", keptNight.Notes);
        var keptHabit = await verifyDb.HabitEntries.SingleAsync(h => h.UserId == demo.Id && h.Date == yesterdayVerify);
        Assert.Equal("Habitude manuelle existante", keptHabit.Notes);
        Assert.False(await verifyDb.SleepEntries.AnyAsync(e => e.UserId == demo.Id && e.Date == todayVerify));
        Assert.False(await verifyDb.HabitEntries.AnyAsync(h => h.UserId == demo.Id && h.Date == todayVerify));

        Assert.Equal(33, await verifyDb.SleepEntries.CountAsync(e => e.UserId == demo.Id));
        Assert.Equal(36, await verifyDb.HabitEntries.CountAsync(h => h.UserId == demo.Id));
        Assert.Equal(33, await verifyDb.SleepScores.CountAsync(s => s.UserId == demo.Id));

        // Vérification du compte ami parrainé et de la récompense de parrainage (+1 crédit)
        var friend = await verifyDb.Users.SingleAsync(u => u.Email == DemoReferral.FriendEmail);
        Assert.Equal(AccountStatus.Active, friend.Status);
        Assert.Equal(8, await verifyDb.SleepEntries.CountAsync(e => e.UserId == friend.Id));
        Assert.Equal(8, await verifyDb.HabitEntries.CountAsync(h => h.UserId == friend.Id));
        Assert.Equal(8, await verifyDb.SleepScores.CountAsync(s => s.UserId == friend.Id));

        var referral = await verifyDb.Referrals.SingleAsync(r => r.ReferredUserId == friend.Id);
        Assert.Equal(demo.Id, referral.ReferrerUserId);
        Assert.NotNull(referral.RewardedAt);

        var overview = await credits.GetAsync(demo.Id);
        Assert.Equal(RegistrationRules.FreeCredits + 1, overview.Balance);
        Assert.Single(overview.Transactions, t => t.Type == CreditTransactionType.ReferralReward && t.Amount == 1);
    }
}
