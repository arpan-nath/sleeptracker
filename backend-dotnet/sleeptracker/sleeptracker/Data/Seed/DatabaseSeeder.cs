using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Data.Seed;

public static class DatabaseSeeder
{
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

        // Matériel de démonstration (développement seulement)
        await DemoEquipment.SeedAsync(context);
    }

    private static async Task SeedRolesAsync(
        RoleManager<IdentityRole> roleManager)
    {
        string[] roles =
        {
            "User",
            "AdminUtilisateur",
            "AdminMateriel",
            "AdminArticle",
            "GestionnaireAdministrateur",
            "SuperAdmin"
        };

        foreach (var role in roles)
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
        const string email = "demo@sleeptracker.local";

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
            "SleepTracker123!"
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