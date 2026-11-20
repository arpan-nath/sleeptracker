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

    [Fact]
    public void Maximums_de_qualite_superieurs_au_total_sont_refuses()
    {
        var options = new ScoringOptions();
        options.Quality.SubjectiveMaxPoints = 20; // 20 + 10 + 5 > 30

        Assert.True(Validate(options).Failed);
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
