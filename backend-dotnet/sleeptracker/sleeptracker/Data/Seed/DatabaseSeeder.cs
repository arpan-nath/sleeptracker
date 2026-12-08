using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Data.Seed;

public static class DatabaseSeeder
{
    public const string DemoEmail = "demo@sleeptracker.local";
    internal const string DemoPassword = "SleepTracker123!";

    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var context = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<AppUser>>();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole>>();

        await context.Database.MigrateAsync();

        await SeedRolesAsync(roleManager);
        await SeedUsersAsync(userManager, context);
        await DemoAdministrator.SeedAsync(scope.ServiceProvider);
        await DemoRoleAdministrators.SeedAsync(scope.ServiceProvider);

        // Données de démonstration (développement seulement), associées au compte de démonstration
        if (await userManager.FindByEmailAsync(DemoEmail) is { } demo)
        {
            await DemoArticles.SeedAsync(context, demo.Id);
            // 10 crédits offerts, comme à une inscription : la démonstration des rapports en a besoin
            await DemoCredits.SeedAsync(context, demo.Id);
            // Nuits, habitudes, scores, séries, régularité/irrégularités et expérience personnelle
            await DemoSleepData.SeedAsync(scope.ServiceProvider, demo);
            // Compte ami parrainé et récompense de parrainage (+1 crédit)
            await DemoReferral.SeedAsync(scope.ServiceProvider, demo);
        }

        // Matériel de démonstration (développement seulement)
        await DemoEquipment.SeedAsync(context);
        // Jeu manuel déjà en base (--seed-manual-test-data) : complète ses images manquantes, sans en écraser aucune
        await ManualTestData.FillMissingImagesAsync(context);

        if (await userManager.FindByEmailAsync(DemoEmail) is { } demoForEngagement)
        {
            var friend = await userManager.FindByEmailAsync(DemoReferral.FriendEmail);
            await DemoEngagement.SeedAsync(context, demoForEngagement.Id, friend?.Id);
        }
    }

    /// <summary>Rôles de l'app : « User » est donné à chaque inscription, les autres à l'administration.</summary>
    public static IReadOnlyList<string> Roles { get; } =
    [
        "User",
        "Redacteur",
        "AdminUtilisateur",
        "AdminMateriel",
        "AdminArticle",
        "GestionnaireAdministrateur",
        "SuperAdmin"
    ];

    /// <summary>
    /// Hors développement : crée les rôles manquants, sans migration ni données de démonstration (les migrations passent
    /// par le bundle, voir documentation/deploiement.md). Une base injoignable ou pas encore migrée n'empêche pas l'app
    /// de démarrer : l'erreur est journalisée et /health la signale.
    /// </summary>
    public static async Task EnsureRolesAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            using var scope = services.CreateScope();
            await SeedRolesAsync(scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Création des rôles impossible au démarrage : base injoignable ou migrations non appliquées. " +
                                "Les inscriptions échoueront tant que les rôles n'existent pas.");
        }
    }

    private static async Task SeedRolesAsync(
        RoleManager<IdentityRole> roleManager)
    {
        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(
                    new IdentityRole(role)
                );
            }
        }
    }

    private static async Task SeedUsersAsync(
        UserManager<AppUser> userManager,
        ApplicationDbContext context)
    {
        const string email = DemoEmail;

        var user = await userManager.FindByEmailAsync(email);

        if (user is not null)
            return;

        user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,

            DateOfBirth = new DateOnly(2000, 1, 1),
            Timezone = "America/Toronto",
            TargetSleepHours = 8,
            Goal = "Améliorer la régularité du sommeil",

            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,

            Status = AccountStatus.Active
        };

        var result = await userManager.CreateAsync(
            user,
            DemoPassword
        );

        if (!result.Succeeded)
        {
            var errors = string.Join(
                ", ",
                result.Errors.Select(e => e.Description)
            );

            throw new InvalidOperationException(
                $"Impossible de créer l'utilisateur de démonstration : {errors}"
            );
        }

        await userManager.AddToRoleAsync(user, "User");

        var preferences = new UserPreference
        {
            UserId = user.Id,
            PreferredLanguage = "fr",
            Theme = Theme.Crepuscule,
            AutomaticTheme = true
        };

        context.UserPreferences.Add(preferences);

        await context.SaveChangesAsync();
    }
}