using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using sleeptracker.Data.Seed;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Admin;

public sealed class DemoRoleAdministratorsTests
{
    private const string Password = "MotDePasse123!";

    private sealed class EnvironmentStub(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static ServiceProvider Services(string environment, string? password, UserManager<AppUser>? users = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new EnvironmentStub(environment));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Seed:AdminPassword"] = password }).Build());
        if (users is not null) services.AddSingleton(users);
        return services.BuildServiceProvider();
    }

    private static readonly (string Email, string Role)[] Attendus =
    [
        ("admin-utilisateurs@sleeptracker.local", "AdminUtilisateur"),
        ("admin-materiel@sleeptracker.local", "AdminMateriel"),
        ("admin-articles@sleeptracker.local", "AdminArticle"),
        ("gestionnaire-admins@sleeptracker.local", "GestionnaireAdministrateur")
    ];

    private static async Task<UserManager<AppUser>> PrepareAsync(ApiFactory factory, IServiceScope scope)
    {
        _ = factory.Server;
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in DatabaseSeeder.Roles)
            if (!await roles.RoleExistsAsync(role)) Assert.True((await roles.CreateAsync(new(role))).Succeeded);
        return scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
    }

    [Fact]
    public void Les_quatre_comptes_couvrent_les_quatre_roles_specialises()
    {
        Assert.Equal(Attendus.Order(), DemoRoleAdministrators.Accounts.Select(a => (a.Email, a.Role)).Order());
    }

    [Theory]
    [InlineData("Production", Password)]
    [InlineData("Staging", Password)]
    [InlineData("Development", null)]
    [InlineData("Development", "  ")]
    public async Task Hors_developpement_ou_sans_secret_rien_nest_cree(string environment, string? password)
    {
        using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var users = await PrepareAsync(factory, scope);
        using var services = Services(environment, password, users);
        await DemoRoleAdministrators.SeedAsync(services);
        foreach (var (email, _) in Attendus)
            Assert.Null(await users.FindByEmailAsync(email));
    }

    [Fact]
    public async Task En_developpement_chaque_compte_a_exactement_son_role_et_son_profil()
    {
        using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var users = await PrepareAsync(factory, scope);
        using var services = Services("Development", Password, users);
        await DemoRoleAdministrators.SeedAsync(services);
        foreach (var (email, role) in Attendus)
        {
            var user = await users.FindByEmailAsync(email);
            Assert.NotNull(user);
            Assert.True(user.EmailConfirmed);
            Assert.Equal(AccountStatus.Active, user.Status);
            Assert.Equal(new[] { role }, await users.GetRolesAsync(user));
            Assert.True(await users.CheckPasswordAsync(user, Password));
        }
    }

    [Fact]
    public async Task Relancer_le_seed_ne_duplique_rien_et_garde_le_mot_de_passe()
    {
        using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var users = await PrepareAsync(factory, scope);
        using (var services = Services("Development", Password, users))
            await DemoRoleAdministrators.SeedAsync(services);
        var before = users.Users.Count();
        using (var services = Services("Development", "AutreMotDePasse123!", users))
            await DemoRoleAdministrators.SeedAsync(services);
        Assert.Equal(before, users.Users.Count());
        var user = await users.FindByEmailAsync("admin-materiel@sleeptracker.local");
        Assert.True(await users.CheckPasswordAsync(user!, Password));
        Assert.Single(await users.GetRolesAsync(user!));
    }

    [Fact]
    public async Task Compte_existant_jamais_promu()
    {
        using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var users = await PrepareAsync(factory, scope);
        var existing = new AppUser { Email = "admin-articles@sleeptracker.local", UserName = "admin-articles@sleeptracker.local",
            DateOfBirth = new(2000, 1, 1), Timezone = "America/Toronto", Goal = "Test", TargetSleepHours = 8 };
        Assert.True((await users.CreateAsync(existing, Password)).Succeeded);
        using var services = Services("Development", "AutreMotDePasse123!", users);
        await DemoRoleAdministrators.SeedAsync(services);
        Assert.Empty(await users.GetRolesAsync(existing));
        Assert.True(await users.CheckPasswordAsync(existing, Password));
    }
}
