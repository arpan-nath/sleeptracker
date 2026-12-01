// LocalAiHabitLinksWriter (évolution #55) : seuls des chiffres agrégés partent vers Ollama, la réponse est validée,
// et le fournisseur suit Reports:Ai:Provider comme les rapports. Appels HTTP simulés : Ollama n'est pas nécessaire.
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using sleeptracker.DTOs.Habits;
using sleeptracker.Services.Habits;
using sleeptracker.Services.Habits.Ai;
using sleeptracker.Services.Reports.Ai;
using static sleeptracker.Tests.Reports.LocalAiReportWriterTests;

namespace sleeptracker.Tests.Habits;

public sealed class LocalAiHabitLinksWriterTests
{
    private static readonly HabitLinksDto Links = new(new(2026, 9, 1), new(2026, 11, 29), 90, 24, 5, 3m,
    [
        new("alcohol", "1", 6, 18, 64.5m, 78.2m, -13.7m, HabitLinkStatus.Lower),
        new("late-caffeine", "14:00", 8, 16, 75m, 76m, -1m, HabitLinkStatus.Similar),
        new("long-nap", "30", 2, 22, null, null, null, HabitLinkStatus.Insufficient)
    ]);

    [Fact]
    public async Task Transmet_uniquement_les_chiffres_des_habitudes_comparables()
    {
        using var handler = new Handler(async (request, ct) =>
        {
            Assert.Equal("http://127.0.0.1:11434/api/chat", request.RequestUri!.ToString());
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = body.RootElement;
            Assert.False(root.GetProperty("stream").GetBoolean());
            Assert.False(root.TryGetProperty("tools", out _));
            Assert.Contains("association", root.GetProperty("messages")[0].GetProperty("content").GetString());
            var data = root.GetProperty("messages")[1].GetProperty("content").GetString()!;
            using var json = JsonDocument.Parse(data);
            Assert.Equal(new[] { "windowDays", "pairedNights", "minimumNightsPerSide", "similarThreshold", "habits" },
                json.RootElement.EnumerateObject().Select(p => p.Name));
            var habits = json.RootElement.GetProperty("habits").EnumerateArray().ToList();
            // L'habitude sans assez de nuits n'est pas transmise ; aucune date ni identifiant
            Assert.Equal(new[] { "alcohol (1 drink or more)", "caffeine after 14:00" },
                habits.Select(h => h.GetProperty("habit").GetString()));
            Assert.Equal(new[] { "habit", "nightsWith", "nightsWithout", "averageWith", "averageWithout", "difference", "status" },
                habits[0].EnumerateObject().Select(p => p.Name));
            Assert.DoesNotContain("2026", data);
            return Envelope("""{"summary":"Les jours avec alcool, votre score moyen est de 64,5/100 contre 78,2/100."}""");
        });
        using var client = new HttpClient(handler);

        var text = await Writer(client).WriteAsync(Links);

        Assert.Equal("Les jours avec alcool, votre score moyen est de 64,5/100 contre 78,2/100.", text);
    }

    [Theory]
    [InlineData("""{"summary":""}""")]
    [InlineData("""{"summary":"   "}""")]
    [InlineData("""{"summary":"Texte.","extra":"refusé"}""")]
    [InlineData("""pas du JSON""")]
    // Chiffre inventé (55) ou arrondi autrement (64 au lieu de 64,5) : le texte sans IA est gardé
    [InlineData("""{"summary":"Les jours avec alcool, votre score moyen est de 55/100."}""")]
    [InlineData("""{"summary":"Les jours avec alcool, votre score moyen est de 64/100."}""")]
    public async Task Refuse_une_reponse_invalide(string content)
    {
        using var client = new HttpClient(new Handler((_, _) => Task.FromResult(Envelope(content))));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Writer(client).WriteAsync(Links));
    }

    [Fact]
    public async Task Refuse_un_texte_trop_long()
    {
        var content = JsonSerializer.Serialize(new { summary = new string('a', LocalAiHabitLinksWriter.MaxSummaryLength + 1) });
        using var client = new HttpClient(new Handler((_, _) => Task.FromResult(Envelope(content))));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Writer(client).WriteAsync(Links));
    }

    [Fact]
    public async Task Delai_depasse_donne_une_erreur_neutre()
    {
        using var client = new HttpClient(new Handler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return Envelope("""{"summary":"Trop tard."}""");
        }));
        await Assert.ThrowsAsync<TimeoutException>(() => Writer(client, 1).WriteAsync(Links));
    }

    [Theory]
    [InlineData("Auto", "Development", typeof(DemoHabitLinksWriter))]
    [InlineData("Auto", "Testing", typeof(DemoHabitLinksWriter))]
    [InlineData("Auto", "Production", typeof(UnavailableHabitLinksWriter))]
    [InlineData("Disabled", "Development", typeof(UnavailableHabitLinksWriter))]
    [InlineData("Ollama", "Production", typeof(LocalAiHabitLinksWriter))]
    public async Task Meme_fournisseur_que_les_rapports(string provider, string environment, Type expected)
    {
        using var host = new HostBuilder().UseEnvironment(environment)
            .ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?> { ["Reports:Ai:Provider"] = provider }))
            .ConfigureServices((c, s) =>
            {
                s.AddLogging(); s.AddLocalization();
                s.AddReportAi(c.Configuration, c.HostingEnvironment);
            }).Build();
        await host.StartAsync();
        using var scope = host.Services.CreateScope();
        Assert.IsType(expected, scope.ServiceProvider.GetRequiredService<IHabitLinksWriter>());
        await host.StopAsync();
    }

    [Theory]
    [InlineData("Après 14 h, ou 2 p.m., sur 90 jours et 24 nuits : 64,5/100 contre 78.2/100, soit 13,7 points de moins (6 nuits sur 18).")]
    [InlineData("Aucun chiffre ici.")]
    public void Accepte_les_chiffres_transmis(string summary) =>
        Assert.True(LocalAiHabitLinksWriter.CitesOnlyKnownFigures(summary, Links));

    [Fact]
    public void Ignore_les_chiffres_des_habitudes_sans_assez_de_nuits()
    {
        // La sieste (2 nuits avec, 22 sans) n'est pas comparée : ses chiffres ne doivent pas être cités
        Assert.False(LocalAiHabitLinksWriter.CitesOnlyKnownFigures("Siestes : 2 nuits contre 22.", Links));
    }

    [Fact]
    public void Conversion_12h_appliquee_seulement_a_l_heure_d_un_seuil_horaire()
    {
        var withMinutesThreshold = new HabitLinksDto(new(2026, 9, 1), new(2026, 11, 29), 90, 20, 5, 3m,
        [
            new(HabitScoreLinks.Screens, "30", 8, 12, 68.5m, 77.5m, -9m, HabitLinkStatus.Lower)
        ]);
        // Un seuil en minutes (30) ne doit pas autoriser 30 − 12 = 18
        Assert.True(LocalAiHabitLinksWriter.CitesOnlyKnownFigures("Écrans 30 min : 68,5/100 contre 77,5/100.", withMinutesThreshold));
        Assert.False(LocalAiHabitLinksWriter.CitesOnlyKnownFigures("Écrans 18 min : 68,5/100 contre 77,5/100.", withMinutesThreshold));

        var withClockMinutes = new HabitLinksDto(new(2026, 9, 1), new(2026, 11, 29), 90, 20, 5, 3m,
        [
            new(HabitScoreLinks.LateCaffeine, "14:30", 8, 12, 68.5m, 77.5m, -9m, HabitLinkStatus.Lower)
        ]);
        // Pour 14:30, 2:30 PM (2 et 30) est autorisé mais les minutes (30) ne doivent pas autoriser 18
        Assert.True(LocalAiHabitLinksWriter.CitesOnlyKnownFigures("After 2:30 PM: 68.5/100 vs 77.5/100.", withClockMinutes));
        Assert.False(LocalAiHabitLinksWriter.CitesOnlyKnownFigures("18 points de moins.", withClockMinutes));

        var withMidnightClock = new HabitLinksDto(new(2026, 9, 1), new(2026, 11, 29), 90, 20, 5, 3m,
        [
            new(HabitScoreLinks.LateCaffeine, "00:30", 8, 11, 68.5m, 77.5m, -9m, HabitLinkStatus.Lower)
        ]);
        // Pour 00:30, 12:30 AM (12 et 30) est autorisé
        Assert.True(LocalAiHabitLinksWriter.CitesOnlyKnownFigures("After 12:30 AM: 68.5/100 vs 77.5/100.", withMidnightClock));
    }

    [Fact]
    public void Chaque_habitude_a_une_description_pour_l_ia()
    {
        foreach (var definition in HabitScoreLinks.Definitions(new()))
            Assert.NotEmpty(LocalAiHabitLinksWriter.Describe(
                new(definition.Key, definition.Threshold, 5, 5, 1, 1, 0, HabitLinkStatus.Similar)));
    }

    private static LocalAiHabitLinksWriter Writer(HttpClient client, int seconds = 120) =>
        new(client, Options.Create(new LocalAiOptions { TimeoutSeconds = seconds }));
}
