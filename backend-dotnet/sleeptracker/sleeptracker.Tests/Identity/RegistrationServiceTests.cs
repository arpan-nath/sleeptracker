using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
using sleeptracker.DTOs.Identity;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Identity;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Identity;

// Vrais UserManager, magasins Identity et transactions relationnelles ; aucun envoi de courriel ou cookie.
public sealed class RegistrationServiceTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ServiceProvider provider;
    private readonly IServiceScope scope;
    private readonly ApplicationDbContext db;
    private readonly FailPreferences failure = new();
    private IRegistrationService Service => scope.ServiceProvider.GetRequiredService<IRegistrationService>();
    private static readonly DateTimeOffset Now = new(2026, 11, 25, 2, 0, 0, TimeSpan.Zero);
    private static RegisterAccountCommand Valid => new("demo@example.com", "ValidPass123!", "ValidPass123!",
        new DateOnly(2000, 1, 1), "America/Toronto", 7.5m, "Dormir régulièrement", true, "es");

    public RegistrationServiceTests()
    {
        connection.Open();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).AddInterceptors(failure).Options;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ApplicationDbContext>(_ => new SqliteApplicationDbContext(options));
        services.AddSingleton<TimeProvider>(new FixedTime());
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddScoped<ReferralService>();
        services.AddIdentityCore<AppUser>(o => { o.User.RequireUniqueEmail = true; o.Password.RequiredLength = 8; })
            .AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddScoped<IRegistrationService, RegistrationService>();
        provider = services.BuildServiceProvider();
        scope = provider.CreateScope();
        db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.EnsureCreated();
        db.Roles.Add(new IdentityRole(RegistrationRules.UserRole) { NormalizedName = "USER" });
        db.SaveChanges();
    }

    private sealed class FixedTime : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
    private sealed class FailPreferences : SaveChangesInterceptor
    {
        public bool Enabled { get; set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Enabled && eventData.Context!.ChangeTracker.Entries<UserPreference>().Any(e => e.State == EntityState.Added))
                throw new DbUpdateException("Échec simulé de la dernière étape.");
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task Inscription_cree_compte_role_dix_credits_et_preferences_sans_connecter()
    {
        var result = await Service.RegisterAsync(Valid with { Email = "  demo@example.com  ", Goal = "  Dormir régulièrement  " });
        Assert.True(result.Succeeded);
        Assert.Empty(result.Errors);
        var user = await db.Users.SingleAsync();
        Assert.Equal(result.UserId, user.Id);
        Assert.Equal("demo@example.com", user.Email);
        Assert.Equal("Dormir régulièrement", user.Goal);
        Assert.Equal(7.5m, user.TargetSleepHours);
        Assert.Equal(AccountStatus.Active, user.Status);
        Assert.Equal(Now.UtcDateTime, user.CreatedAt);
        Assert.Equal(Now.UtcDateTime, user.UpdatedAt);
        Assert.Null(user.LastLoginAt);
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        Assert.True(await manager.CheckPasswordAsync(user, Valid.Password));
        Assert.True(await manager.IsInRoleAsync(user, "User"));
        var credits = await db.CreditTransactions.SingleAsync();
        Assert.Equal(user.Id, credits.UserId);
        Assert.Equal(CreditTransactionType.FreeGrant, credits.Type);
        Assert.Equal(10, credits.Amount);
        Assert.Equal(10, credits.Balance);
        Assert.Equal("registration", credits.ReferenceId);
        var preferences = await db.UserPreferences.SingleAsync();
        Assert.Equal("es", preferences.PreferredLanguage);
        Assert.True(preferences.AutomaticTheme);
    }

    [Fact]
    public async Task Le_parrainage_exige_sept_nuits_depuis_l_inscription_et_respecte_le_plafond()
    {
        var referrals = scope.ServiceProvider.GetRequiredService<ReferralService>();
        var referrer = await Service.RegisterAsync(Valid);
        var code = referrals.CreateCode(referrer.UserId!);
        Assert.Null(await referrals.FindReferrerAsync(code, Valid.Email.ToUpperInvariant(), default));

        var invalid = await Service.RegisterAsync(Valid with { Email = "invalide@example.com", ReferralCode = "!" });
        Assert.True(invalid.Succeeded);
        Assert.Empty(await db.Referrals.ToListAsync());

        var first = await Service.RegisterAsync(Valid with { Email = "filleul@example.com", ReferralCode = code });
        var second = await Service.RegisterAsync(Valid with { Email = "filleul2@example.com", ReferralCode = code });
        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        var start = new DateOnly(2026, 11, 24); // 25 novembre UTC, encore le 24 à Toronto.
        Assert.All(await db.Referrals.ToListAsync(), r => Assert.Equal(start, r.FirstEligibleDate));

        void AddNight(string userId, DateOnly date) => db.SleepEntries.Add(new SleepEntry
        {
            UserId = userId, Date = date, Bedtime = new(23, 0), WakeTime = new(7, 0),
            QualityRating = 7, RefreshmentRating = 7, CreatedAt = Now.UtcDateTime, RecordedTimeZoneId = "America/Toronto"
        });
        AddNight(first.UserId!, start.AddDays(-1));
        for (var day = 0; day < ReferralService.NightsRequired - 1; day++)
            AddNight(first.UserId!, start.AddDays(day));
        await db.SaveChangesAsync();
        await referrals.AwardDueAsync(default);
        Assert.False(await db.CreditTransactions.AnyAsync(t => t.Type == CreditTransactionType.ReferralReward));

        for (var number = 1; number < ReferralService.RewardLimit; number++)
        {
            db.CreditTransactions.Add(new CreditTransaction
            {
                UserId = referrer.UserId, Type = CreditTransactionType.ReferralReward, Amount = 1,
                Balance = RegistrationRules.FreeCredits + number, ReferenceId = $"ancien-parrainage:{number}", CreatedAt = Now.UtcDateTime
            });
        }
        AddNight(first.UserId!, start.AddDays(ReferralService.NightsRequired - 1));
        for (var day = 0; day < ReferralService.NightsRequired; day++)
            AddNight(second.UserId!, start.AddDays(day));
        await db.SaveChangesAsync();

        await referrals.AwardDueAsync(default);
        await referrals.AwardDueAsync(default);

        var rewards = await db.CreditTransactions.Where(t => t.Type == CreditTransactionType.ReferralReward)
            .OrderBy(t => t.Id).ToListAsync();
        Assert.Equal(ReferralService.RewardLimit, rewards.Count);
        Assert.All(rewards, reward => Assert.Equal(referrer.UserId, reward.UserId));
        Assert.Equal(RegistrationRules.FreeCredits + ReferralService.RewardLimit, rewards[^1].Balance);
        var credited = await db.Referrals.SingleAsync(r => r.RewardedAt != null);
        Assert.Equal(first.UserId, credited.ReferredUserId);
        Assert.Null(await referrals.FindReferrerAsync(code, "nouveau@example.com", default));
    }

    public static IEnumerable<object[]> InvalidCommands()
    {
        yield return [Valid with { Email = "" }, "Email"];
        yield return [Valid with { Email = "invalide" }, "Email"];
        yield return [Valid with { Password = "short", ConfirmPassword = "short" }, "Password"];
        yield return [Valid with { ConfirmPassword = "different" }, "ConfirmPassword"];
        yield return [Valid with { DateOfBirth = null }, "DateOfBirth"];
        yield return [Valid with { DateOfBirth = new(2026, 11, 25) }, "DateOfBirth"];
        yield return [Valid with { DateOfBirth = new(1899, 12, 31) }, "DateOfBirth"];
        yield return [Valid with { Timezone = "invalid" }, "Timezone"];
        yield return [Valid with { TargetSleepHours = null }, "TargetSleepHours"];
        yield return [Valid with { TargetSleepHours = 3.5m }, "TargetSleepHours"];
        yield return [Valid with { TargetSleepHours = 12.5m }, "TargetSleepHours"];
        yield return [Valid with { TargetSleepHours = 7.25m }, "TargetSleepHours"];
        yield return [Valid with { Goal = " " }, "Goal"];
        yield return [Valid with { Goal = new string('x', 501) }, "Goal"];
        yield return [Valid with { AcceptSleepDataProcessing = false }, "AcceptSleepDataProcessing"];
    }

    [Theory, MemberData(nameof(InvalidCommands))]
    public async Task Appel_direct_invalide_refuse_sans_creation(RegisterAccountCommand command, string field)
    {
        var result = await Service.RegisterAsync(command);
        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Field == field && e.Code.Length > 0);
        await AssertEmptyAccountData();
    }

    [Theory]
    [InlineData(4)]
    [InlineData(12)]
    public async Task Bornes_objectif_acceptees(int hours)
    {
        Assert.True((await Service.RegisterAsync(Valid with { TargetSleepHours = hours })).Succeeded);
    }

    [Fact]
    public async Task Politique_Identity_appliquee_et_erreurs_associees_au_mot_de_passe()
    {
        var result = await Service.RegisterAsync(Valid with { Password = "abcdefgh", ConfirmPassword = "abcdefgh" });
        Assert.False(result.Succeeded);
        Assert.All(result.Errors, e => Assert.Equal("Password", e.Field));
        await AssertEmptyAccountData();
    }

    [Fact]
    public async Task Courriel_duplique_ne_redonne_pas_de_credits()
    {
        Assert.True((await Service.RegisterAsync(Valid)).Succeeded);
        var result = await Service.RegisterAsync(Valid with { Email = "DEMO@example.com" });
        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Field == "Email");
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Equal(1, await db.UserRoles.CountAsync());
        Assert.Equal(1, await db.CreditTransactions.CountAsync());
        Assert.Equal(1, await db.UserPreferences.CountAsync());
    }

    [Fact]
    public async Task Role_absent_annule_le_compte_deja_cree()
    {
        db.Roles.RemoveRange(db.Roles);
        await db.SaveChangesAsync();
        var result = await Service.RegisterAsync(Valid);
        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "registration_failed");
        await db.SaveChangesAsync();
        await AssertEmptyAccountData();
    }

    [Fact]
    public async Task Echec_des_preferences_annule_compte_role_et_credits_et_permet_un_nouvel_essai()
    {
        failure.Enabled = true;
        Assert.False((await Service.RegisterAsync(Valid)).Succeeded);
        failure.Enabled = false;
        // Une sauvegarde ultérieure ne doit pas ressusciter une inscription partielle.
        await db.SaveChangesAsync();
        await AssertEmptyAccountData();
        Assert.True((await Service.RegisterAsync(Valid)).Succeeded);
        Assert.Equal(1, await db.CreditTransactions.CountAsync());
    }

    [Fact]
    public async Task Annulation_propagee_sans_creation()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service.RegisterAsync(Valid, new CancellationToken(true)));
        await AssertEmptyAccountData();
    }

    private async Task AssertEmptyAccountData()
    {
        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(0, await db.UserRoles.CountAsync());
        Assert.Equal(0, await db.CreditTransactions.CountAsync());
        Assert.Equal(0, await db.UserPreferences.CountAsync());
        Assert.False(db.ChangeTracker.HasChanges());
    }
    public void Dispose() { scope.Dispose(); provider.Dispose(); connection.Dispose(); }
}
