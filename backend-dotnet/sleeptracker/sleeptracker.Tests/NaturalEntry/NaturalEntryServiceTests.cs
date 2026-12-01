// Saisie en langage naturel (#58) : ordre des refus, limite de débit et aucune donnée personnelle journalisée.
using Microsoft.Extensions.Logging;
using sleeptracker.Services;
using sleeptracker.Services.Sleep.NaturalEntry;
using sleeptracker.Tests.Support;

namespace sleeptracker.Tests.NaturalEntry;

public sealed class NaturalEntryServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    [Fact]
    public async Task Proposition_validee_avec_la_date_du_fuseau_de_l_utilisateur()
    {
        var parser = new FakeParser(new("2026-12-01", "23:30", "99:99", 20, 50, 7, 6));
        var result = await Service(parser).ParseAsync("u1", "  Couché à 23 h 30, qualité 7, repos 6  ");

        Assert.Equal(NaturalEntryStatus.Proposed, result.Status);
        Assert.Equal(new NaturalEntryDraft(Today, new(23, 30), null, 20, null, 7, 6), result.Draft);
        Assert.Equal(("Couché à 23 h 30, qualité 7, repos 6", Today), (parser.Sentence, parser.Today));
    }

    [Fact]
    public async Task Aucune_valeur_comprise()
    {
        var result = await Service(new FakeParser(new(Date: "2026-12-01"))).ParseAsync("u1", "Bonne nuit");
        Assert.Equal(NaturalEntryStatus.NothingFound, result.Status);
        Assert.Null(result.Draft);
    }

    [Theory]
    [InlineData(null, NaturalEntryStatus.Empty)]
    [InlineData("  \n ", NaturalEntryStatus.Empty)]
    public async Task Phrase_vide_refusee_sans_appel(string? sentence, NaturalEntryStatus expected)
    {
        var parser = new FakeParser(new());
        Assert.Equal(expected, (await Service(parser).ParseAsync("u1", sentence)).Status);
        Assert.Equal(0, parser.Calls);
    }

    [Fact]
    public async Task Phrase_trop_longue_refusee_sans_appel()
    {
        var parser = new FakeParser(new());
        var exact = new string('a', NaturalEntryValidator.MaxSentenceLength);
        Assert.Equal(NaturalEntryStatus.NothingFound, (await Service(parser).ParseAsync("u1", exact)).Status);
        Assert.Equal(NaturalEntryStatus.TooLong, (await Service(parser).ParseAsync("u1", exact + "a")).Status);
        Assert.Equal(1, parser.Calls);
    }

    [Fact]
    public async Task Sans_fournisseur_refus_propre()
    {
        var service = Service(new UnavailableNaturalEntryParser());
        Assert.False(service.IsAvailable);
        Assert.Equal(NaturalEntryStatus.Unavailable, (await service.ParseAsync("u1", "Couché à 23 h")).Status);
    }

    [Fact]
    public async Task Panne_de_l_ia_sans_journaliser_la_phrase()
    {
        var logger = new ListLogger<NaturalEntryService>();
        var parser = new FakeParser(new()) { Error = new InvalidOperationException("Couché à 23 h secret") };
        var result = await new NaturalEntryService(parser, new NaturalEntryGate(), new FixedClock(), logger)
            .ParseAsync("u1", "Couché à 23 h secret");

        Assert.Equal(NaturalEntryStatus.Failed, result.Status);
        Assert.DoesNotContain(logger.Entries, e => e.Message.Contains("secret") || e.Exception is not null);
    }

    [Fact]
    public async Task Limite_par_utilisateur()
    {
        using var gate = new NaturalEntryGate(2, TimeSpan.FromHours(1));
        var service = new NaturalEntryService(new FakeParser(new(Bedtime: "23:00")), gate, new FixedClock(), new ListLogger<NaturalEntryService>());

        Assert.Equal(NaturalEntryStatus.Proposed, (await service.ParseAsync("u1", "23:00")).Status);
        Assert.Equal(NaturalEntryStatus.Proposed, (await service.ParseAsync("u1", "23:00")).Status);
        Assert.Equal(NaturalEntryStatus.Limited, (await service.ParseAsync("u1", "23:00")).Status);
        // Un autre utilisateur n'est pas touché
        Assert.Equal(NaturalEntryStatus.Proposed, (await service.ParseAsync("u2", "23:00")).Status);
    }

    [Fact]
    public void Une_seule_analyse_a_la_fois_sans_entamer_la_limite()
    {
        using var gate = new NaturalEntryGate(1, TimeSpan.FromHours(1));
        var first = gate.TryEnter("u1");
        Assert.NotNull(first);
        Assert.Null(gate.TryEnter("u2"));       // modèle occupé
        first.Dispose();
        first.Dispose();                        // libération idempotente
        Assert.NotNull(gate.TryEnter("u2"));    // u2 n'a pas perdu sa demande
    }

    private static NaturalEntryService Service(INaturalEntryParser parser) =>
        new(parser, new NaturalEntryGate(), new FixedClock(), new ListLogger<NaturalEntryService>());

    private sealed class FixedClock : IUserClock
    {
        public Task<DateOnly> GetTodayAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(Today);
    }

    private sealed class FakeParser(NaturalEntryCandidate candidate) : INaturalEntryParser
    {
        public int Calls { get; private set; }
        public string? Sentence { get; private set; }
        public DateOnly? Today { get; private set; }
        public Exception? Error { get; init; }
        public bool IsAvailable => true;
        public bool IsDemo => false;

        public Task<NaturalEntryCandidate> ParseAsync(string sentence, DateOnly today, CancellationToken cancellationToken = default)
        {
            Calls++;
            (Sentence, Today) = (sentence, today);
            return Error is null ? Task.FromResult(candidate) : Task.FromException<NaturalEntryCandidate>(Error);
        }
    }
}
