// /health : 200 quand la base répond, 503 quand elle est injoignable, sans connexion requise.
// Et le contexte EF des outils (bundle de migrations) se crée sans base ni configuration.
using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Data;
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
    public void Le_contexte_des_outils_EF_se_cree_sans_configuration()
    {
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);

        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", db.Database.ProviderName);
    }
}
