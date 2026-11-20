// Tests de la configuration du barème : validation (comme ValidateDataAnnotations au démarrage)
// et cohérence entre appsettings.json et les valeurs par défaut de ScoringOptions.
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Tests.Scoring;

public class ScoringOptionsTests
{
    private static ValidateOptionsResult Validate(ScoringOptions options) =>
        new DataAnnotationValidateOptions<ScoringOptions>(Options.DefaultName).Validate(Options.DefaultName, options);

    [Fact]
    public void Bareme_v0_par_defaut_est_valide()
    {
        Assert.True(Validate(new ScoringOptions()).Succeeded);
    }

    [Fact]
    public void Seuils_inverses_sont_refuses()
    {
        var options = new ScoringOptions();
        options.Duration.FullPointsMaxDeviationMinutes = 200; // ≥ ZeroPointsMinDeviationMinutes (180)

        var result = Validate(options);

        Assert.True(result.Failed);
        Assert.Contains("FullPointsMaxDeviationMinutes", result.FailureMessage);
    }

    [Fact]
    public void Valeur_hors_plage_dans_une_sous_section_est_refusee()
    {
        var options = new ScoringOptions();
        options.Routine.DayStartHour = 25; // [Range(0, 23)]

        var result = Validate(options);

        Assert.True(result.Failed);
        Assert.Contains("Scoring:Routine", result.FailureMessage);
    }

    // Seuils incohérents : seuil bas ≥ seuil haut, pourcentage hors de 0 à 100, minutes négatives, points au-delà du maximum.
    public static TheoryData<string, Action<ScoringOptions>> Incoherences() => new()
    {
        { "FullPointsMaxDeviationMinutes", o => o.Duration.FullPointsMaxDeviationMinutes = 180 },  // = ZeroPointsMin (180)
        { "EfficiencyZeroPointsPercent", o => o.Quality.EfficiencyZeroPointsPercent = 85 },        // = EfficiencyFull (85)
        { "EfficiencyZeroPointsPercent", o => o.Quality.EfficiencyZeroPointsPercent = 90 },        // > EfficiencyFull
        { "FullPointsMaxStdDevMinutes", o => o.Routine.FullPointsMaxStdDevMinutes = 120 },         // > ZeroPointsMin (90)
        { "ScreenModerateMinMinutes", o => o.Habits.ScreenModerateMinMinutes = 61 },              // > ScreenModerateMax (60)
        { "MinimumNights", o => o.Routine.MinimumNights = 15 },                                    // > WindowDays (14)
        { "EfficiencyFullPointsPercent", o => o.Quality.EfficiencyFullPointsPercent = 101 },
        { "EfficiencyZeroPointsPercent", o => o.Quality.EfficiencyZeroPointsPercent = -1 },
        { "MinutesPerAwakening", o => o.MinutesPerAwakening = -5 },
        { "FullPointsMaxDeviationMinutes", o => o.Duration.FullPointsMaxDeviationMinutes = -1 },
        { "ZeroPointsMinStdDevMinutes", o => o.Routine.ZeroPointsMinStdDevMinutes = -30 },
        { "ScreenModerateMinMinutes", o => o.Habits.ScreenModerateMinMinutes = -1 },
        { "NapMaxMinutes", o => o.Habits.NapMaxMinutes = -10 },
        { "InsufficientDataPoints", o => o.Routine.InsufficientDataPoints = 31 },                  // > maximum de la régularité (30)
        { "CaffeinePenalty", o => o.Habits.CaffeinePenalty = -1 }
    };

    [Theory]
    [MemberData(nameof(Incoherences))]
    public void Valeur_incoherente_est_refusee(string champ, Action<ScoringOptions> change)
    {
        var options = new ScoringOptions();
        change(options);

        var result = Validate(options);

        Assert.True(result.Failed);
        Assert.Contains(champ, result.FailureMessage);
    }

    [Fact]
    public void Un_maximum_de_points_en_configuration_est_refuse()
    {
        // Les maximums sont des constantes du moteur : une ancienne clé « MaxPoints » ne doit pas passer inaperçue.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Scoring:Duration:MaxPoints"] = "50" })
            .Build();

        Assert.Throws<InvalidOperationException>(() =>
            configuration.GetSection(ScoringOptions.SectionName).Get<ScoringOptions>(o => o.ErrorOnUnknownConfiguration = true));
    }

    [Fact]
    public void Appsettings_reprend_exactement_le_bareme_par_defaut()
    {
        // appsettings.json de l'app est copié dans la sortie des tests (voir sleeptracker.Tests.csproj).
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("app.appsettings.json", optional: false)
            .Build();
        var fromFile = configuration.GetSection(ScoringOptions.SectionName).Get<ScoringOptions>(
            o => o.ErrorOnUnknownConfiguration = true);

        Assert.NotNull(fromFile);
        Assert.True(Validate(fromFile).Succeeded);
        Assert.Equal(JsonSerializer.Serialize(new ScoringOptions()), JsonSerializer.Serialize(fromFile));
    }
}
