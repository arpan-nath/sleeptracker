using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Tests.Api;

public sealed class HomeApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Accueil_public_reprend_la_configuration_et_les_forfaits_actifs()
    {
        using var client = factory.ClientFor(null);
        var home = await client.GetFromJsonAsync<JsonElement>("/api/home");
        using var scope = factory.Services.CreateScope();
        var scoring = scope.ServiceProvider.GetRequiredService<IOptions<ScoringOptions>>().Value;
        Assert.Equal(RegistrationRules.FreeCredits, home.GetProperty("freeCredits").GetInt32());
        Assert.Equal(scoring.MinutesPerAwakening, home.GetProperty("minutesPerAwakening").GetInt32());
        Assert.Equal(scoring.Routine.WindowDays, home.GetProperty("routineWindowDays").GetInt32());
        Assert.Equal(SleepScoreCalculator.MaxTotalScore, home.GetProperty("maxTotalScore").GetInt32());
        using var db = factory.NewDb();
        var packages = await db.CreditPackages.Where(p => p.IsActive).ToListAsync();
        Assert.Contains(packages, p => p.Credits == home.GetProperty("package").GetProperty("credits").GetInt32()
            && p.PriceUsd == home.GetProperty("package").GetProperty("priceUsd").GetDecimal());

        foreach (var package in packages) package.IsActive = false;
        await db.SaveChangesAsync();
        var empty = await client.GetFromJsonAsync<JsonElement>("/api/home");
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("package").ValueKind);
    }
}
