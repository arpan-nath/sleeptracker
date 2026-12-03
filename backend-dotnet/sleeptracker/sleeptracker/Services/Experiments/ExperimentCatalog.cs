// Services/Experiments/ExperimentCatalog.cs — expériences personnelles proposées (évolution #56), fixées dans le code :
// pas de CRUD admin. Les titres et descriptions sont des clés de SharedResource (texte anglais), traduites par les vues ;
// le client React a la même liste dans src/api/experiments.ts.
using sleeptracker.Models;

namespace sleeptracker.Services.Experiments;

/// <param name="Key">Identifiant stable, stocké dans UserExperiment.ExperimentKey.</param>
/// <param name="TitleKey">Titre (clé de localisation).</param>
/// <param name="DescriptionKey">Consigne à suivre (clé de localisation).</param>
/// <param name="DurationNights">Nombre de nuits de l'expérience, à partir du lendemain du lancement.</param>
/// <param name="IsFollowed">La journée d'habitudes respecte-t-elle la consigne ?</param>
/// <param name="CountsLaunchEvening">
/// La consigne ne porte que sur la soirée (écrans avant le coucher) : la journée du lancement compte, puisque
/// l'expérience commence ce soir-là. Sinon, cette journée, saisie en entier, ne dit rien du suivi depuis le lancement.
/// </param>
public sealed record ExperimentDefinition(
    string Key, string TitleKey, string DescriptionKey, int DurationNights, Func<HabitEntry, bool> IsFollowed,
    bool CountsLaunchEvening = false);

public static class ExperimentCatalog
{
    /// <summary>Caféine permise jusqu'à cette heure incluse (même seuil que Scoring:Habits:CaffeineCutoff par défaut).</summary>
    public static readonly TimeOnly CaffeineCutoff = new(14, 0);

    public static IReadOnlyList<ExperimentDefinition> All { get; } = Array.AsReadOnly(new[]
    {
        new ExperimentDefinition("no-screens", "7 evenings without screens",
            "No screen time before bed for 7 nights.", 7,
            h => h.ScreenMinutesBeforeBed == 0, CountsLaunchEvening: true),
        new ExperimentDefinition("no-late-caffeine", "No caffeine after 2 p.m.",
            "Your last coffee, tea or energy drink at 2 p.m. at the latest, for 7 days.", 7,
            h => h.CaffeineLastTime is null || h.CaffeineLastTime <= CaffeineCutoff),
        new ExperimentDefinition("no-alcohol", "7 days without alcohol",
            "No alcoholic drink for 7 days.", 7,
            h => h.AlcoholDrinks == 0),
        new ExperimentDefinition("daily-exercise", "30 minutes of activity a day",
            "At least 30 minutes of physical activity each day, for 7 days.", 7,
            h => h.ExerciseMinutes >= 30)
    });

    public static ExperimentDefinition? Find(string? key) =>
        All.FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.Ordinal));
}
