using Microsoft.AspNetCore.Identity;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Data.Seed;

/// <summary>
/// Un compte de démonstration par rôle administratif spécialisé, avec les mêmes garde-fous que
/// <see cref="DemoAdministrator"/> : développement seulement, mot de passe lu dans <c>Seed:AdminPassword</c>
/// (le même secret pour tous les comptes de démonstration), rien sans secret.
/// </summary>
public static class DemoRoleAdministrators
{
    public static IReadOnlyList<(string Email, string Role)> Accounts { get; } =
    [
        ("admin-utilisateurs@sleeptracker.local", "AdminUtilisateur"),
        ("admin-materiel@sleeptracker.local", "AdminMateriel"),
        ("admin-articles@sleeptracker.local", "AdminArticle"),
        ("gestionnaire-admins@sleeptracker.local", "GestionnaireAdministrateur")
    ];

    public static async Task SeedAsync(IServiceProvider services)
    {
        if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment()) return;
        var password = services.GetRequiredService<IConfiguration>()["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(password)) return;
        var users = services.GetRequiredService<UserManager<AppUser>>();
        foreach (var (email, role) in Accounts)
        {
            // Ne jamais promouvoir un compte existant ni changer son mot de passe au redémarrage.
            if (await users.FindByEmailAsync(email) is not null) continue;
            var now = DateTime.UtcNow;
            var user = new AppUser
            {
                UserName = email, Email = email, EmailConfirmed = true,
                Status = AccountStatus.Active,
                CreatedAt = now, UpdatedAt = now
            };
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded)
                throw new InvalidOperationException($"Création du compte de démonstration {email} impossible : " +
                    string.Join(", ", created.Errors.Select(e => e.Code)));
            var assigned = await users.AddToRoleAsync(user, role);
            if (!assigned.Succeeded)
                throw new InvalidOperationException($"Attribution du rôle {role} impossible : " +
                    string.Join(", ", assigned.Errors.Select(e => e.Code)));
        }
    }
}
