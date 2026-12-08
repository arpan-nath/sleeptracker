using System.Net;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.Data;
using sleeptracker.Models;
using sleeptracker.Services.Payments;
using sleeptracker.Tests.Scoring;

namespace sleeptracker.Tests.Payments;

public sealed class LocalPricingTests : IDisposable
{
    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext db;

    public LocalPricingTests()
    {
        connection.Open();
        db = new SqliteApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    [Theory]
    [InlineData("America/Toronto", "CA", "CAD")]
    [InlineData("Europe/Paris", "FR", "EUR")]
    [InlineData("Asia/Tokyo", "JP", "JPY")]
    [InlineData("America/Mexico_City", "MX", "MXN")]
    [InlineData("America/New_York", "US", "USD")]
    public void Fuseau_donne_le_pays_et_sa_devise(string timeZone, string country, string currency)
    {
        Assert.Equal(country, TimeZoneRegions.CountryOf(timeZone));
        Assert.Equal(currency, TimeZoneRegions.CurrencyOf(country));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("UTC")]
    [InlineData("Mars/Olympus")]
    public void Fuseau_sans_pays_ne_donne_aucune_devise(string? timeZone) =>
        Assert.Null(TimeZoneRegions.CurrencyOf(TimeZoneRegions.CountryOf(timeZone)));

    [Fact]
    public void Prix_converti_arrondi_aux_decimales_de_la_devise()
    {
        Assert.Equal(0, TimeZoneRegions.DecimalsOf("JPY"));
        Assert.Equal(2, TimeZoneRegions.DecimalsOf("EUR"));
        Assert.Equal(1607m, new LocalPrice("JPY", 0, 160.66m).Convert(10m));
        Assert.Equal(14.26m, new LocalPrice("CAD", 2, 1.4262m).Convert(10m));
    }

    [Theory]
    [InlineData("Europe/Paris", "EUR")]
    [InlineData("America/Toronto", "CAD")]
    public async Task Devise_suit_le_fuseau_du_profil(string timeZone, string currency)
    {
        await AddUserAsync(timeZone);
        var local = await new LocalPricing(db, new FixedRates()).ForUserAsync("alice");
        Assert.NotNull(local);
        Assert.Equal((currency, 2, FixedRates.Rates[currency]), (local.Currency, local.Decimals, local.Rate));
    }

    [Theory]
    [InlineData("America/New_York")]
    [InlineData("UTC")]
    [InlineData("America/Bogota")]
    public async Task USD_fuseau_inconnu_ou_taux_absent_gardent_le_prix_en_USD(string timeZone)
    {
        await AddUserAsync(timeZone);
        Assert.Null(await new LocalPricing(db, new FixedRates()).ForUserAsync("alice"));
    }

    [Fact]
    public async Task Taux_BCE_lus_une_seule_fois_puis_gardes_en_cache()
    {
        var handler = new RatesHandler(HttpStatusCode.OK, """{"amount":1.0,"base":"USD","date":"2026-12-08","rates":{"CAD":1.4262,"EUR":0.922}}""");
        var rates = NewRates(handler);
        Assert.Equal(0.922m, await rates.UsdRateAsync("EUR"));
        Assert.Equal(1.4262m, await rates.UsdRateAsync("CAD"));
        Assert.Null(await rates.UsdRateAsync("COP"));
        Assert.Equal(1, handler.Calls);
        Assert.Equal("/v1/latest?base=USD", handler.Path);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "")]
    [InlineData(HttpStatusCode.OK, "{invalide")]
    public async Task Service_de_taux_en_panne_donne_le_prix_en_USD(HttpStatusCode status, string body) =>
        Assert.Null(await NewRates(new RatesHandler(status, body)).UsdRateAsync("EUR"));

    private static FrankfurterExchangeRates NewRates(RatesHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri(FrankfurterExchangeRates.BaseUrl) },
            new MemoryCache(new MemoryCacheOptions()), NullLogger<FrankfurterExchangeRates>.Instance);

    private async Task AddUserAsync(string timeZone)
    {
        db.Users.Add(new AppUser { Id = "alice", Timezone = timeZone, TargetSleepHours = 8, Goal = "Test", DateOfBirth = new(2000, 1, 1) });
        await db.SaveChangesAsync();
    }

    private sealed class FixedRates : IExchangeRates
    {
        public static readonly Dictionary<string, decimal> Rates = new() { ["EUR"] = 0.922m, ["CAD"] = 1.4262m };
        public Task<decimal?> UsdRateAsync(string currency, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rates.TryGetValue(currency, out var rate) ? rate : (decimal?)null);
    }

    private sealed class RatesHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string? Path { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Path = request.RequestUri?.PathAndQuery;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}

// Pour les tests de contrôleurs : devise fixe, ou null (prix en USD seulement).
public sealed class StubLocalPricing(LocalPrice? price = null) : ILocalPricing
{
    public Task<LocalPrice?> ForUserAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(price);
}
