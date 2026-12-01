// Saisie en langage naturel (#58) : lecture de démonstration et appel Ollama (seulement la phrase et la date du jour).
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Reports.Ai;
using sleeptracker.Services.Sleep.NaturalEntry;
using sleeptracker.Tests.Reports;

namespace sleeptracker.Tests.NaturalEntry;

public sealed class NaturalEntryParsersTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    // ---------- Démonstration ----------

    [Theory]
    [InlineData("Couché à 23 h 30, levé à 7 h, endormi en 20 min, réveillé deux fois, qualité 7, reposé 6.")]
    [InlineData("In bed at 11:30 pm, up at 7 am, fell asleep in 20 min, woke up twice, quality 7, rested 6.")]
    [InlineData("Acostado a las 23:30, levantado a las 7:00, dormido en 20 min, me desperté dos veces, calidad 7, descansado 6.")]
    public async Task Demo_lit_les_exemples_des_trois_langues(string sentence)
    {
        var candidate = await new DemoNaturalEntryParser().ParseAsync(sentence, Today);
        var draft = NaturalEntryValidator.Validate(candidate, Today, sentence);
        Assert.Equal(new NaturalEntryDraft(Today, new(23, 30), new(7, 0), 20, 2, 7, 6), draft);
    }

    [Fact]
    public async Task Demo_laisse_vide_ce_qui_n_est_pas_dit()
    {
        const string sentence = "Couché à minuit, aucun réveil.";
        var draft = NaturalEntryValidator.Validate(await new DemoNaturalEntryParser().ParseAsync(sentence, Today), Today, sentence);
        Assert.Equal(new NaturalEntryDraft(Today, new(0, 0), null, null, 0, null, null), draft);
    }

    [Fact]
    public async Task Demo_sans_valeur_comprise()
    {
        const string sentence = "J'ai très bien dormi.";
        var draft = NaturalEntryValidator.Validate(await new DemoNaturalEntryParser().ParseAsync(sentence, Today), Today, sentence);
        Assert.False(draft.HasValues);
    }

    [Theory]
    [InlineData("Endormi en 1005 min, 102 réveils.")]
    [InlineData("Endormi en -5 min, -2 réveils.")]
    public async Task Demo_ne_tronque_pas_les_nombres_hors_bornes(string sentence)
    {
        var draft = NaturalEntryValidator.Validate(await new DemoNaturalEntryParser().ParseAsync(sentence, Today), Today, sentence);
        Assert.Null(draft.SleepOnsetMinutes);
        Assert.Null(draft.Awakenings);
    }

    [Fact]
    public void Date_rejetee_signalee_parmi_les_champs_a_completer()
    {
        var missing = sleeptracker.Models.ViewModels.Tracking.NaturalEntryViewModel.Missing(
            new sleeptracker.Models.ViewModels.Tracking.SleepEntryInputModel { Date = null, Bedtime = new(23, 0) });
        Assert.Equal("Date", missing[0]);
        Assert.DoesNotContain("Bedtime", missing);
    }

    // ---------- Ollama ----------

    [Fact]
    public async Task Ollama_recoit_seulement_la_phrase_et_la_date_avec_un_schema_strict()
    {
        const string sentence = "Couché à 23 h 30, qualité 7.";
        using var handler = new LocalAiReportWriterTests.Handler(async (request, ct) =>
        {
            Assert.Equal("http://127.0.0.1:11434/api/chat", request.RequestUri!.ToString());
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = body.RootElement;
            Assert.False(root.GetProperty("stream").GetBoolean());
            Assert.False(root.TryGetProperty("tools", out _));
            var format = root.GetProperty("format");
            Assert.False(format.GetProperty("additionalProperties").GetBoolean());
            Assert.Equal(new[] { "date", "bedtime", "wakeTime", "sleepOnsetMinutes", "awakenings", "qualityRating", "refreshmentRating" },
                format.GetProperty("properties").EnumerateObject().Select(p => p.Name));
            using var input = JsonDocument.Parse(root.GetProperty("messages")[1].GetProperty("content").GetString()!);
            Assert.Equal(new[] { "today", "sentence" }, input.RootElement.EnumerateObject().Select(p => p.Name));
            Assert.Equal("2026-12-01", input.RootElement.GetProperty("today").GetString());
            Assert.Equal(sentence, input.RootElement.GetProperty("sentence").GetString());
            return LocalAiReportWriterTests.Envelope("""{"date":"2026-12-01","bedtime":"23:30","wakeTime":null,"sleepOnsetMinutes":null,"awakenings":null,"qualityRating":7,"refreshmentRating":null}""");
        });
        using var client = new HttpClient(handler);

        var candidate = await Parser(client).ParseAsync(sentence, Today);

        Assert.Equal(new NaturalEntryCandidate("2026-12-01", "23:30", null, null, null, 7, null), candidate);
    }

    public static TheoryData<Func<HttpResponseMessage>> BadResponses => new()
    {
        () => new HttpResponseMessage(HttpStatusCode.InternalServerError),
        () => LocalAiReportWriterTests.Envelope("pas du json"),
        () => LocalAiReportWriterTests.Envelope("[1,2]"),
        () => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { done = true, done_reason = "length", message = new { content = "{}" } }))
        },
        () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string(' ', 20_000) + "{}", Encoding.UTF8) }
    };

    [Theory]
    [MemberData(nameof(BadResponses))]
    public async Task Ollama_reponse_inexploitable_echoue_sans_texte_externe(Func<HttpResponseMessage> response)
    {
        using var handler = new LocalAiReportWriterTests.Handler((_, _) => Task.FromResult(response()));
        using var client = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Parser(client).ParseAsync("phrase privée", Today));
        Assert.DoesNotContain("phrase privée", error.Message);
    }

    [Fact]
    public async Task Ollama_inaccessible_echoue()
    {
        using var handler = new LocalAiReportWriterTests.Handler((_, _) => throw new HttpRequestException("phrase privée"));
        using var client = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Parser(client).ParseAsync("phrase privée", Today));
        Assert.DoesNotContain("phrase privée", error.Message);
    }

    [Fact]
    public async Task Ollama_delai_limite_a_30_secondes_au_plus()
    {
        using var handler = new LocalAiReportWriterTests.Handler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new UnreachableException();
        });
        using var client = new HttpClient(handler);
        await Assert.ThrowsAsync<TimeoutException>(() => Parser(client, seconds: 1).ParseAsync("phrase", Today));
    }

    private static LocalAiNaturalEntryParser Parser(HttpClient client, int seconds = 120) =>
        new(client, Options.Create(new LocalAiOptions { TimeoutSeconds = seconds }));

    private sealed class UnreachableException : Exception;
}
