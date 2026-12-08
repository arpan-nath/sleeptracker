using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using sleeptracker.Data;

namespace sleeptracker.Services.Payments;

// Devise locale déduite du fuseau horaire du profil (AppUser.Timezone) : fuseau IANA → pays (table tzdb zone.tab,
// domaine public, dans Assets/TimeZones) → devise (RegionInfo). Changer de fuseau change donc la devise affichée
// et le pays transmis à Stripe. Les prix restent fixés et facturés en USD.
public static class TimeZoneRegions
{
    private static readonly Lazy<FrozenDictionary<string, string>> Countries = new(Load);
    private static readonly ConcurrentDictionary<string, int> Decimals = new(StringComparer.Ordinal);

    // Code pays ISO à deux lettres du fuseau, ou null (UTC, fuseau absent de la table).
    public static string? CountryOf(string? timeZoneId) =>
        timeZoneId is not null && Countries.Value.TryGetValue(timeZoneId.Trim(), out var country) ? country : null;

    // Code ISO 4217 de la devise du pays, ou null si le pays est inconnu.
    public static string? CurrencyOf(string? country)
    {
        if (string.IsNullOrWhiteSpace(country)) return null;
        try
        {
            var currency = new RegionInfo(country).ISOCurrencySymbol;
            return currency.Length == 3 && currency.All(char.IsAsciiLetterUpper) ? currency : null;
        }
        catch (ArgumentException) { return null; }
    }

    // Nombre de décimales d'usage de la devise (0 pour JPY, 2 pour EUR…), d'après une culture du pays qui l'emploie.
    public static int DecimalsOf(string currency) => Decimals.GetOrAdd(currency, code =>
        CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .Where(c => CurrencyOfCulture(c) == code)
            .Select(c => c.NumberFormat.CurrencyDecimalDigits)
            .DefaultIfEmpty(2)
            .First());

    private static string? CurrencyOfCulture(CultureInfo culture)
    {
        try { return new RegionInfo(culture.Name).ISOCurrencySymbol; }
        catch (ArgumentException) { return null; }
    }

    private static FrozenDictionary<string, string> Load()
    {
        using var stream = typeof(TimeZoneRegions).Assembly.GetManifestResourceStream("sleeptracker.zone.tab")
            ?? throw new InvalidOperationException("Table des fuseaux horaires (zone.tab) introuvable.");
        using var reader = new StreamReader(stream);
        var countries = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith('#')) continue;
            // Colonnes : pays, coordonnées, fuseau, commentaire facultatif.
            var columns = line.Split('\t');
            if (columns.Length >= 3 && columns[0].Length == 2) countries.TryAdd(columns[2], columns[0]);
        }
        return countries.ToFrozenDictionary(StringComparer.Ordinal);
    }
}

// Prix affiché en devise locale : approximatif (taux de la BCE), Stripe applique son propre taux au paiement.
public sealed record LocalPrice(string Currency, int Decimals, decimal Rate)
{
    public decimal Convert(decimal priceUsd) => Math.Round(priceUsd * Rate, Decimals, MidpointRounding.AwayFromZero);
}

public interface ILocalPricing
{
    // Null si le fuseau ne donne pas de devise, si c'est l'USD ou si aucun taux n'est disponible : prix en USD seulement.
    Task<LocalPrice?> ForUserAsync(string userId, CancellationToken cancellationToken = default);
}

public sealed class LocalPricing(ApplicationDbContext db, IExchangeRates rates) : ILocalPricing
{
    public async Task<LocalPrice?> ForUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        var timeZone = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => u.Timezone).SingleOrDefaultAsync(cancellationToken);
        var currency = TimeZoneRegions.CurrencyOf(TimeZoneRegions.CountryOf(timeZone));
        if (currency is null or "USD") return null;
        var rate = await rates.UsdRateAsync(currency, cancellationToken);
        return rate is > 0 ? new LocalPrice(currency, TimeZoneRegions.DecimalsOf(currency), rate.Value) : null;
    }
}

public interface IExchangeRates
{
    // Valeur d'un dollar américain dans la devise, ou null si elle n'est pas publiée ou si le service ne répond pas.
    Task<decimal?> UsdRateAsync(string currency, CancellationToken cancellationToken = default);
}

// Tests et environnements sans accès réseau : aucune conversion, prix en USD.
public sealed class NoExchangeRates : IExchangeRates
{
    public Task<decimal?> UsdRateAsync(string currency, CancellationToken cancellationToken = default) =>
        Task.FromResult<decimal?>(null);
}

// Taux de référence de la Banque centrale européenne via Frankfurter (gratuit, sans clé, une trentaine de devises).
// Une seule requête pour toutes les devises, gardée 12 h ; en cas d'échec, nouvel essai après 10 min.
public sealed class FrankfurterExchangeRates(HttpClient http, IMemoryCache cache, ILogger<FrankfurterExchangeRates> logger) : IExchangeRates
{
    public const string BaseUrl = "https://api.frankfurter.dev/";
    private const string CacheKey = "exchange-rates:usd";

    public async Task<decimal?> UsdRateAsync(string currency, CancellationToken cancellationToken = default)
    {
        var all = await cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            var loaded = await LoadAsync(cancellationToken);
            entry.AbsoluteExpirationRelativeToNow = loaded.Count > 0 ? TimeSpan.FromHours(12) : TimeSpan.FromMinutes(10);
            return loaded;
        });
        return all is not null && all.TryGetValue(currency, out var rate) && rate > 0 ? rate : null;
    }

    private async Task<FrozenDictionary<string, decimal>> LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync("v1/latest?base=USD", cancellationToken);
            response.EnsureSuccessStatusCode();
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            var payload = await JsonSerializer.DeserializeAsync<RatesPayload>(body, JsonSerializerOptions.Web, cancellationToken);
            return (payload?.Rates ?? []).ToFrozenDictionary(StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
            || ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Taux de change indisponibles : prix affichés en USD seulement.");
            return FrozenDictionary<string, decimal>.Empty;
        }
    }

    private sealed record RatesPayload(Dictionary<string, decimal>? Rates);
}
