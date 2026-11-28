using Microsoft.AspNetCore.Identity;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Data.Seed;

/// <summary>Compte distinct, créé uniquement en développement avec un secret local explicite.</summary>
public static class DemoAdministrator
{
    public const string Email = "admin@sleeptracker.local";

    public static async Task SeedAsync(IServiceProvider services)
    {
        if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment()) return;
        var password = services.GetRequiredService<IConfiguration>()["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(password)) return;
        var users = services.GetRequiredService<UserManager<AppUser>>();
        // Ne jamais promouvoir un compte existant ni changer son mot de passe au redémarrage.
        if (await users.FindByEmailAsync(Email) is not null) return;
        var now = DateTime.UtcNow;
        var user = new AppUser
        {
            UserName = Email, Email = Email, EmailConfirmed = true,
            DateOfBirth = new(2000, 1, 1), Timezone = "America/Toronto", TargetSleepHours = 8,
            Goal = "Compte de démonstration administratif", Status = AccountStatus.Active,
            CreatedAt = now, UpdatedAt = now
        };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
            throw new InvalidOperationException("Création du compte admin de démonstration impossible : " +
                string.Join(", ", created.Errors.Select(e => e.Code)));
        var assigned = await users.AddToRoleAsync(user, "SuperAdmin");
        if (!assigned.Succeeded)
            throw new InvalidOperationException("Attribution du rôle de démonstration impossible : " +
                string.Join(", ", assigned.Errors.Select(e => e.Code)));
    }
}
