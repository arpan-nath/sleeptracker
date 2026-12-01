// Saisie en langage naturel (#58) : la réponse de l'analyseur est vérifiée champ par champ, sans rien inventer.
using System.Text.Json;
using sleeptracker.Services.Sleep.NaturalEntry;

namespace sleeptracker.Tests.NaturalEntry;

public sealed class NaturalEntryValidatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private const string Sentence = "Couché à 23 h 30, levé à 7 h, endormi en 20 min, réveillé deux fois, qualité 7, reposé 6.";

    [Fact]
    public void Garde_les_valeurs_valides_de_la_phrase()
    {
        var draft = NaturalEntryValidator.Validate(new NaturalEntryCandidate(
            "2026-12-01", "23:30", "07:00", 20, 2, 7, 6), Today, Sentence);

        Assert.Equal(new NaturalEntryDraft(Today, new(23, 30), new(7, 0), 20, 2, 7, 6), draft);
        Assert.True(draft.HasValues);
    }

    [Theory]
    [InlineData("2026-12-02")]       // futur
    [InlineData("2026-11-23")]       // plus de 7 jours avant
    [InlineData("01/12/2026")]       // format inattendu
    [InlineData("2026-12-01T00:00")]
    [InlineData("")]
    [InlineData(null)]
    public void Date_hors_bornes_ou_mal_formee_laissee_vide(string? date) =>
        Assert.Null(NaturalEntryValidator.Validate(new NaturalEntryCandidate(Date: date), Today, Sentence).Date);

    [Fact]
    public void Date_jusqu_a_sept_jours_acceptee() =>
        Assert.Equal(Today.AddDays(-7),
            NaturalEntryValidator.Validate(new NaturalEntryCandidate(Date: "2026-11-24"), Today, Sentence).Date);

    [Theory]
    [InlineData("24:00")]
    [InlineData("7:00")]
    [InlineData("07:00:00")]
    [InlineData("7h")]
    [InlineData("11:30 PM")]
    [InlineData("23:60")]
    public void Heure_mal_formee_laissee_vide(string time)
    {
        var draft = NaturalEntryValidator.Validate(new NaturalEntryCandidate(Bedtime: time, WakeTime: time), Today, Sentence);
        Assert.Null(draft.Bedtime);
        Assert.Null(draft.WakeTime);
    }

    [Theory]
    [InlineData(-1, 21, 0, 11)]
    [InlineData(301, -1, 11, 0)]
    [InlineData(int.MaxValue, int.MinValue, -5, 100)]
    public void Nombres_hors_bornes_laisses_vides(int onset, int awakenings, int quality, int refreshment)
    {
        var draft = NaturalEntryValidator.Validate(new NaturalEntryCandidate(
            SleepOnsetMinutes: onset, Awakenings: awakenings, QualityRating: quality, RefreshmentRating: refreshment),
            Today, "notes 0 11 100 -5 301 -1 21");
        Assert.Equal(new NaturalEntryDraft(null, null, null, null, null, null, null), draft);
        Assert.False(draft.HasValues);
    }

    [Fact]
    public void Bornes_incluses()
    {
        var draft = NaturalEntryValidator.Validate(new NaturalEntryCandidate(
            SleepOnsetMinutes: 300, Awakenings: 0, QualityRating: 1, RefreshmentRating: 10), Today, "qualité 1, repos 10");
        Assert.Equal((300, 0, 1, 10), (draft.SleepOnsetMinutes, draft.Awakenings, draft.QualityRating, draft.RefreshmentRating));
    }

    [Theory]
    [InlineData("J'ai bien dormi, réveillé reposé.")]   // adjectifs : aucune note écrite
    [InlineData("Qualité 17 sur 20")]                   // 7 seulement dans 17
    [InlineData("Endormi après 7,5 minutes")]           // 7 seulement dans 7,5
    public void Note_absente_de_la_phrase_laissee_vide(string sentence)
    {
        var draft = NaturalEntryValidator.Validate(new NaturalEntryCandidate(QualityRating: 7, RefreshmentRating: 7), Today, sentence);
        Assert.Null(draft.QualityRating);
        Assert.Null(draft.RefreshmentRating);
    }

    [Theory]
    [InlineData("quality 7/10", 7)]
    [InlineData("calidad siete", 7)]
    [InlineData("qualité Huit", 8)]
    [InlineData("rested ten", 10)]
    [InlineData("noté 6.", 6)]
    public void Note_ecrite_en_chiffres_ou_en_mot(string sentence, int rating) =>
        Assert.True(NaturalEntryValidator.Mentions(sentence, rating));

    [Fact]
    public void Lit_le_json_champ_par_champ()
    {
        var candidate = NaturalEntryValidator.FromJson("""
            {"date":"2026-12-01","bedtime":"23:30","wakeTime":7,"sleepOnsetMinutes":"20","awakenings":2.5,
             "qualityRating":7,"refreshmentRating":null,"notes":"inventé","score":99}
            """);
        // Types inattendus → null ; propriétés inconnues (notes, score) jamais utilisées
        Assert.Equal(new NaturalEntryCandidate("2026-12-01", "23:30", null, null, null, 7, null), candidate);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"texte\"")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("")]
    public void Json_qui_n_est_pas_un_objet_refuse(string content) =>
        Assert.ThrowsAny<JsonException>(() => NaturalEntryValidator.FromJson(content));

    [Fact]
    public void Json_trop_profond_refuse() =>
        Assert.ThrowsAny<JsonException>(() => NaturalEntryValidator.FromJson("""{"a":{"b":{"c":{"d":{"e":1}}}}}"""));

    [Theory]
    [InlineData("  Couché\nà 23 h\t30  ", "Couché à 23 h 30")]
    [InlineData("a\u0000b", "a b")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    public void Normalise_la_phrase(string? sentence, string expected) =>
        Assert.Equal(expected, NaturalEntryValidator.Normalize(sentence));
}
