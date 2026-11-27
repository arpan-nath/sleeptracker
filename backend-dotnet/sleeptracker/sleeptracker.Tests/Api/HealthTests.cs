// /health : 200 quand la base répond, 503 quand elle est injoignable, sans connexion requise.
// Hors développement, les rôles Identity sont créés au démarrage ; le contexte EF des outils (bundle) se crée sans configuration.
using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using sleeptracker.DTOs.Identity;
using sleeptracker.Services.Identity;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Api;

public sealed class HealthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Health_repond_200_quand_la_base_repond()
    {
        var response = await factory.ClientFor(null).GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_repond_503_quand_la_base_est_injoignable()
    {
        var unreachable = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"Data Source={Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "absent.db")};Mode=ReadOnly")
            .Options;
        using var broken = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            services.AddScoped<ApplicationDbContext>(_ => new SqliteApplicationDbContext(unreachable))));

        var response = await broken.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Hors_developpement_les_roles_sont_crees_au_demarrage_et_l_inscription_fonctionne()
    {
        _ = factory.Server; // démarre l'app (environnement Testing : pas de seed de développement)
        using var scope = factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in DatabaseSeeder.Roles)
            Assert.True(await roles.RoleExistsAsync(role), $"Rôle {role} absent");

        var result = await scope.ServiceProvider.GetRequiredService<IRegistrationService>().RegisterAsync(new RegisterAccountCommand(
            "nouveau@test.local", "MotDePasse123!", "MotDePasse123!", new DateOnly(2000, 1, 1), "America/Toronto", 8m,
            "Mieux dormir", AcceptSleepDataProcessing: true));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Le_contexte_des_outils_EF_se_cree_sans_configuration()
    {
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);

        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", db.Database.ProviderName);
    }
}
