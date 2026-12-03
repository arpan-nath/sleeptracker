// Texte de démonstration (aucun fournisseur d'IA choisi) : traduit, valide, déterministe, composante la plus faible d'abord.
using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using sleeptracker.DTOs.Habits;
using sleeptracker.DTOs.Reports;
using sleeptracker.Services.Reports.Ai;

namespace sleeptracker.Tests.Reports;

public class DemoAiReportWriterTests
{
    private static readonly ReportScoresDto Scores = new()
    {
        Start = new(2026, 10, 10), End = new(2026, 10, 16), Nights = 7, ScoredNights = 7, AverageScore = 82,
        AverageDurationScore = 37.7m, AverageQualityScore = 23.1m, AverageRoutineScore = 12m,
        AverageSleepMinutes = 445, TargetSleepMinutes = 480, AverageGapMinutes = -35, AverageQuality = 7.7m,
        BedtimeStdDevMinutes = 37, WakeTimeStdDevMinutes = 31
    };

    private static async Task<ReportRecommendationsDto> WriteIn(string culture, ReportScoresDto? scores = null)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(culture);
        try
        {
            return await new DemoAiReportWriter(ReportServiceTests.Localizer(), NullLogger<DemoAiReportWriter>.Instance).WriteAsync(scores ?? Scores);
        }
        finally
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("fr", "Sur 7 nuits, votre Score de Sommeil moyen est de 82/100 et vous avez dormi 7 h 25 par nuit en moyenne, pour un objectif de 8 h 00.")]
    [InlineData("en", "Over 7 nights, your average Sleep Score is 82/100 and you slept 7 h 25 per night on average, for a goal of 8 h 00.")]
    [InlineData("es", "En 7 noches, su Puntuación de Sueño media es de 82/100 y durmió 7 h 25 por noche de media, para un objetivo de 8 h 00.")]
    public async Task Resume_traduit_a_partir_des_chiffres(string culture, string expected)
    {
        var text = await WriteIn(culture);

        Assert.Equal(expected, text.Summary);
        Assert.Equal(ReportRecommendationsDto.DemoSource, text.Source);
        Assert.True(text.IsValid());
    }

    [Fact]
    public async Task Recommandations_commencent_par_la_composante_la_plus_faible()
    {
        var text = await WriteIn("fr");

        // Régularité 12/30 (40 %) < qualité 23,1/30 (77 %) < durée 37,7/40 (94 %)
        Assert.Equal(["Gardez des horaires réguliers.", "Surveillez la qualité de votre sommeil.", "Protégez votre temps de sommeil."],
            text.Items.Select(i => i.Title));
        Assert.Contains("± 37 min", text.Items[0].Text);
        Assert.Equal(text, await WriteIn("fr") with { Items = text.Items });
    }

    [Fact]
    public async Task Liens_habitudes_repris_avec_le_rappel_association()
    {
        var links = new HabitLinksDto(Scores.Start, Scores.End, 7, 12, 5, 3m,
            [new("alcohol", "1", 5, 7, 70m, 90m, -20m, HabitLinkStatus.Lower)]);

        var text = await WriteIn("fr", Scores with { HabitLinks = links });

        var habits = text.Items[^1];
        Assert.Equal("Regardez ce qui accompagne vos nuits.", habits.Title);
        Assert.Contains("70,0/100, soit 20 points de moins qu’après les autres jours (90,0/100)", habits.Text);
        Assert.Contains("pas d’une cause", habits.Text);
        Assert.True(text.IsValid());
    }

    [Fact]
    public async Task Sans_ecart_net_aucune_recommandation_sur_les_habitudes()
    {
        var links = new HabitLinksDto(Scores.Start, Scores.End, 7, 12, 5, 3m,
            [new("alcohol", "1", 5, 7, 80m, 81m, -1m, HabitLinkStatus.Similar)]);

        var text = await WriteIn("fr", Scores with { HabitLinks = links });

        Assert.Equal(3, text.Items.Count);
    }

    [Fact]
    public async Task Sans_habitude_comparable_aucune_recommandation_sur_les_habitudes()
    {
        var links = new HabitLinksDto(Scores.Start, Scores.End, 7, 3, 5, 3m,
            [new("alcohol", "1", 1, 2, null, null, null, HabitLinkStatus.Insufficient)]);

        var text = await WriteIn("fr", Scores with { HabitLinks = links });

        Assert.Equal(3, text.Items.Count);
    }
}
