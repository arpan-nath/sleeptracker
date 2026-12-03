using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Reports;
using sleeptracker.Services.Reports.Ai;

namespace sleeptracker.Tests.Reports;

public sealed class LocalAiReportWriterTests
{
    private const string Valid = """{"summary":"Résumé du suivi.","items":["regular-hours"]}""";

    [Theory]
    [InlineData("fr", "français")]
    [InlineData("en", "English")]
    [InlineData("es", "español")]
    public async Task Transmet_uniquement_les_agregats_et_la_langue_sans_outils(string culture, string language)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            using var handler = new Handler(async (request, ct) =>
            {
                Assert.Equal("http://127.0.0.1:11434/api/chat", request.RequestUri!.ToString());
                Assert.Equal(HttpMethod.Post, request.Method);
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
                var root = body.RootElement;
                Assert.Equal("qwen3:8b", root.GetProperty("model").GetString());
                Assert.False(root.GetProperty("stream").GetBoolean());
                Assert.False(root.GetProperty("think").GetBoolean());
                Assert.False(root.TryGetProperty("tools", out _));
                Assert.Contains(language, root.GetProperty("messages")[0].GetProperty("content").GetString());
                using var data = JsonDocument.Parse(root.GetProperty("messages")[1].GetProperty("content").GetString()!);
                Assert.Equal(65, data.RootElement.GetProperty("averageScore").GetInt32());
                Assert.Equal(JsonValueKind.Null, data.RootElement.GetProperty("averageQualityScore").ValueKind);
                Assert.Equal(new[] { "start", "end", "nights", "scoredNights", "averageScore", "averageDurationScore",
                    "averageQualityScore", "averageRoutineScore", "averageSubjectivePoints", "averageEfficiencyPoints",
                    "averageRefreshmentPoints", "averageSleepMinutes", "targetSleepMinutes", "averageGapMinutes",
                    "averageQuality", "bedtimeStdDevMinutes", "wakeTimeStdDevMinutes" },
                    data.RootElement.EnumerateObject().Select(p => p.Name));
                return Envelope(Valid);
            });
            using var client = new HttpClient(handler);
            var result = await Writer(client).WriteAsync(new ReportScoresDto
            {
                AverageScore = 65, Nights = 7,
                NightList = [new(new(2026, 11, 1), new(23, 0), new(7, 0), 480, 7, 65)]
            });
            Assert.True(result.IsValid());
            Assert.Equal("ollama:qwen3:8b", result.Source);
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Fact]
    public async Task Ne_transmet_ni_score_d_habitudes_ni_comparaisons_au_modele()
    {
        using var handler = new Handler(async (request, ct) =>
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            using var data = JsonDocument.Parse(body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!);
            Assert.False(data.RootElement.TryGetProperty("habitScore", out _));
            Assert.False(data.RootElement.TryGetProperty("habitLinks", out _));
            return Envelope(Valid);
        });
        using var client = new HttpClient(handler);
        var links = new HabitLinksDto(new(2026, 10, 1), new(2026, 10, 30), 30, 12, 5, 3m,
            [new("alcohol", "1", 5, 7, 70m, 90m, -20m, HabitLinkStatus.Lower)]);

        var result = await Writer(client).WriteAsync(new ReportScoresDto
        {
            AverageScore = 65, Nights = 12, HabitScore = new(12, 70m), HabitLinks = links
        });

        var localizer = ReportServiceTests.Localizer();
        Assert.Equal(localizer["Aim for consistent bedtimes and wake-up times."].Value, Assert.Single(result.Items).Text);
    }

    [Theory]
    [InlineData("pas du JSON")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"summary\":\"Résumé\",\"items\":[]}")]
    [InlineData("{\"summary\":\"Résumé\",\"items\":[null]}")]
    [InlineData("{\"source\":\"demo\",\"summary\":\"Résumé\",\"items\":[]}")]
    [InlineData("""{"summary":"Résumé","items":["no-alcohol"]}""")]
    [InlineData("""{"summary":"Résumé","items":["regular-hours","regular-hours"]}""")]
    [InlineData("""{"summary":"Résumé","items":[{"title":"Horaires","text":"Texte libre"}]}""")]
    public async Task Refuse_le_contenu_invalide_sans_le_reprendre_dans_les_erreurs(string content)
    {
        using var client = new HttpClient(new Handler((_, _) => Task.FromResult(Envelope(content))));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Writer(client).WriteAsync(new()));
        Assert.Null(error.InnerException);
        Assert.DoesNotContain(content, error.Message);
    }

    [Theory]
    [InlineData("{\"done\":false}")]
    [InlineData("{\"done\":true,\"done_reason\":\"length\"}")]
    [InlineData("{\"done\":true,\"done_reason\":\"stop\",\"message\":null}")]
    [InlineData("<html>erreur sensible</html>")]
    public async Task Refuse_les_enveloppes_incompletes_ou_invalides(string body)
    {
        using var client = new HttpClient(new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(body) })));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Writer(client).WriteAsync(new()));
    }

    [Theory]
    [InlineData(404)]
    [InlineData(500)]
    [InlineData(302)]
    public async Task Refuse_les_erreurs_HTTP_sans_exposer_le_corps(int status)
    {
        using var client = new HttpClient(new Handler((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)
            { Content = new StringContent("donnees-sensibles") })));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Writer(client).WriteAsync(new()));
        Assert.DoesNotContain("donnees-sensibles", error.ToString());
    }

    [Fact]
    public async Task Refuse_une_reponse_trop_longue_et_un_texte_hors_limites()
    {
        foreach (var content in new[] { new string('a', 70000), JsonSerializer.Serialize(new
            { summary = new string('a', 1501), items = new[] { "regular-hours" } }) })
        {
            using var client = new HttpClient(new Handler((_, _) => Task.FromResult(Envelope(content))));
            await Assert.ThrowsAsync<InvalidOperationException>(() => Writer(client).WriteAsync(new()));
        }
    }

    [Fact]
    public async Task Gere_une_panne_reseau_sans_exception_externe()
    {
        using var client = new HttpClient(new Handler((_, _) => throw new HttpRequestException("contenu-sensible")));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Writer(client).WriteAsync(new()));
        Assert.Null(error.InnerException);
        Assert.DoesNotContain("contenu-sensible", error.ToString());
    }

    [Fact]
    public async Task Borne_le_delai_et_respecte_l_annulation()
    {
        using var client = new HttpClient(new Handler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return Envelope(Valid);
        }));
        await Assert.ThrowsAsync<TimeoutException>(() => Writer(client, 1).WriteAsync(new()));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Writer(client).WriteAsync(new(), cancellation.Token));
    }

    [Theory]
    [InlineData("Auto", "Development", typeof(DemoAiReportWriter))]
    [InlineData("Auto", "Testing", typeof(DemoAiReportWriter))]
    [InlineData("Auto", "Production", typeof(UnavailableAiReportWriter))]
    [InlineData("Disabled", "Development", typeof(UnavailableAiReportWriter))]
    [InlineData("Ollama", "Development", typeof(LocalAiReportWriter))]
    [InlineData("Ollama", "Production", typeof(LocalAiReportWriter))]
    public async Task Selectionne_le_fournisseur_configure(string provider, string environment, Type expected)
    {
        using var host = Host(provider, environment);
        await host.StartAsync();
        using var scope = host.Services.CreateScope();
        Assert.IsType(expected, scope.ServiceProvider.GetRequiredService<IAiReportWriter>());
        await host.StopAsync();
    }

    [Theory]
    [InlineData("Provider", "inconnu")]
    [InlineData("Provider", "")]
    [InlineData("BaseUrl", "file:///tmp/")]
    [InlineData("BaseUrl", "http://user:secret@localhost/")]
    [InlineData("TimeoutSeconds", "0")]
    [InlineData("Model", "qwen3:cloud")]
    public async Task Refuse_la_configuration_invalide_au_demarrage(string key, string value)
    {
        using var host = Host("Ollama", "Testing", key, value);
        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
    }

    private static IHost Host(string provider, string environment, string? key = null, string? value = null)
    {
        var settings = new Dictionary<string, string?> { ["Reports:Ai:Provider"] = provider };
        if (key is not null) settings["Reports:Ai:" + key] = value;
        return new HostBuilder().UseEnvironment(environment)
            .ConfigureAppConfiguration(c => c.AddInMemoryCollection(settings))
            .ConfigureServices((c, s) =>
            {
                s.AddLogging(); s.AddLocalization();
                s.AddReportAi(c.Configuration, c.HostingEnvironment);
            }).Build();
    }

    private static LocalAiReportWriter Writer(HttpClient client, int seconds = 120) =>
        new(client, Options.Create(new LocalAiOptions { TimeoutSeconds = seconds }), ReportServiceTests.Localizer());
    internal static HttpResponseMessage Envelope(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new { done = true, done_reason = "stop", message = new { content } }))
    };
    internal sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
