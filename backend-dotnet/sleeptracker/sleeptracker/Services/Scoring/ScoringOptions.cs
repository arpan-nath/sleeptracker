// Services/Scoring/ScoringOptions.cs — barème du Score de Sommeil, lu dans la section "Scoring" de appsettings.json.
// Toutes les valeurs du barème vivent ici : le calculateur ne contient aucun seuil en dur.
// Les valeurs par défaut sont celles du barème v0 (documentation/scoring/hypotheses-v0.md) et doivent rester
// identiques à appsettings.json (vérifié par un test).
using System.ComponentModel.DataAnnotations;

namespace sleeptracker.Services.Scoring;

public sealed class ScoringOptions : IValidatableObject
{
    public const string SectionName = "Scoring";

    /// <summary>Version du barème, recopiée dans le détail de chaque score (ComponentsJson).</summary>
    [Required, MinLength(1)]
    public string Version { get; set; } = "v0";

    /// <summary>Minutes retirées de la durée réelle par réveil nocturne.</summary>
    [Range(0, 120)]
    public int MinutesPerAwakening { get; set; } = 5;

    public DurationScoringOptions Duration { get; set; } = new();
    public QualityScoringOptions Quality { get; set; } = new();
    public RoutineScoringOptions Routine { get; set; } = new();
    public HabitScoringOptions Habits { get; set; } = new();

    // ValidateDataAnnotations ne descend pas dans les sous-objets : on les valide ici,
    // avec les règles qui lient deux valeurs entre elles.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var results = new List<ValidationResult>();
        foreach (var (name, section) in new (string, object)[]
                 {
                     (nameof(Duration), Duration), (nameof(Quality), Quality),
                     (nameof(Routine), Routine), (nameof(Habits), Habits)
                 })
        {
            var sectionResults = new List<ValidationResult>();
            Validator.TryValidateObject(section, new ValidationContext(section), sectionResults, validateAllProperties: true);
            results.AddRange(sectionResults.Select(r =>
                new ValidationResult($"{SectionName}:{name} : {r.ErrorMessage}", r.MemberNames.Select(m => $"{name}.{m}"))));
        }

        if (Duration.FullPointsMaxDeviationMinutes >= Duration.ZeroPointsMinDeviationMinutes)
            results.Add(new ValidationResult(
                "Scoring:Duration : FullPointsMaxDeviationMinutes doit être inférieur à ZeroPointsMinDeviationMinutes."));

        if (Quality.EfficiencyZeroPointsPercent >= Quality.EfficiencyFullPointsPercent)
            results.Add(new ValidationResult(
                "Scoring:Quality : EfficiencyZeroPointsPercent doit être inférieur à EfficiencyFullPointsPercent."));

        if (Quality.SubjectiveMaxPoints + Quality.EfficiencyMaxPoints + Quality.RefreshmentMaxPoints > Quality.MaxPoints)
            results.Add(new ValidationResult(
                "Scoring:Quality : la somme des maximums (subjective + efficacité + repos) dépasse MaxPoints."));

        if (Routine.FullPointsMaxStdDevMinutes >= Routine.ZeroPointsMinStdDevMinutes)
            results.Add(new ValidationResult(
                "Scoring:Routine : FullPointsMaxStdDevMinutes doit être inférieur à ZeroPointsMinStdDevMinutes."));

        if (Routine.BedtimeMaxPoints + Routine.WakeTimeMaxPoints > Routine.MaxPoints)
            results.Add(new ValidationResult(
                "Scoring:Routine : BedtimeMaxPoints + WakeTimeMaxPoints dépasse MaxPoints."));

        if (Routine.InsufficientDataPoints > Routine.MaxPoints)
            results.Add(new ValidationResult("Scoring:Routine : InsufficientDataPoints dépasse MaxPoints."));

        if (Routine.MinimumNights > Routine.WindowDays)
            results.Add(new ValidationResult("Scoring:Routine : MinimumNights dépasse WindowDays."));

        if (Habits.ScreenModerateMinMinutes > Habits.ScreenModerateMaxMinutes)
            results.Add(new ValidationResult(
                "Scoring:Habits : ScreenModerateMinMinutes doit être inférieur ou égal à ScreenModerateMaxMinutes."));

        return results;
    }
}

/// <summary>Durée (0-40) : écart entre la durée réelle et l'objectif de l'utilisateur.</summary>
public sealed class DurationScoringOptions
{
    [Range(0, 100)]
    public decimal MaxPoints { get; set; } = 40;

    /// <summary>Écart (minutes) jusqu'auquel tous les points sont donnés.</summary>
    [Range(0, 1440)]
    public int FullPointsMaxDeviationMinutes { get; set; } = 30;

    /// <summary>Écart (minutes) à partir duquel aucun point n'est donné. Linéaire entre les deux.</summary>
    [Range(1, 1440)]
    public int ZeroPointsMinDeviationMinutes { get; set; } = 180;
}

/// <summary>Qualité (0-30) = subjective + efficacité + sensation de repos.</summary>
public sealed class QualityScoringOptions
{
    [Range(0, 100)]
    public decimal MaxPoints { get; set; } = 30;

    /// <summary>Points par point de QualityRating (1-10).</summary>
    [Range(0, 100)]
    public decimal SubjectivePointsPerRating { get; set; } = 1.5m;

    [Range(0, 100)]
    public decimal SubjectiveMaxPoints { get; set; } = 15;

    [Range(0, 100)]
    public decimal EfficiencyMaxPoints { get; set; } = 10;

    /// <summary>Efficacité (durée réelle ÷ temps au lit, en %) à partir de laquelle tous les points sont donnés.</summary>
    [Range(0, 100)]
    public decimal EfficiencyFullPointsPercent { get; set; } = 85;

    /// <summary>Efficacité (%) jusqu'à laquelle aucun point n'est donné. Linéaire entre les deux.</summary>
    [Range(0, 100)]
    public decimal EfficiencyZeroPointsPercent { get; set; } = 65;

    /// <summary>Points par point de RefreshmentRating (1-10).</summary>
    [Range(0, 100)]
    public decimal RefreshmentPointsPerRating { get; set; } = 0.5m;

    [Range(0, 100)]
    public decimal RefreshmentMaxPoints { get; set; } = 5;
}

/// <summary>Régularité (0-30) : écart-type des heures de coucher et de lever sur une fenêtre de jours.</summary>
public sealed class RoutineScoringOptions
{
    [Range(0, 100)]
    public decimal MaxPoints { get; set; } = 30;

    /// <summary>Nombre de jours de la fenêtre, se terminant à la date de la nuit (incluse).</summary>
    [Range(1, 366)]
    public int WindowDays { get; set; } = 14;

    /// <summary>En dessous de ce nombre de nuits dans la fenêtre, la régularité vaut InsufficientDataPoints.</summary>
    [Range(1, 366)]
    public int MinimumNights { get; set; } = 3;

    [Range(0, 100)]
    public decimal InsufficientDataPoints { get; set; } = 15;

    /// <summary>Heure de début de la « journée » pour comparer des heures qui traversent minuit (18 → 18 h).</summary>
    [Range(0, 23)]
    public int DayStartHour { get; set; } = 18;

    [Range(0, 100)]
    public decimal BedtimeMaxPoints { get; set; } = 15;

    [Range(0, 100)]
    public decimal WakeTimeMaxPoints { get; set; } = 15;

    /// <summary>Écart-type (minutes) jusqu'auquel tous les points sont donnés (coucher et lever).</summary>
    [Range(0, 1440)]
    public int FullPointsMaxStdDevMinutes { get; set; } = 30;

    /// <summary>Écart-type (minutes) à partir duquel aucun point n'est donné. Linéaire entre les deux.</summary>
    [Range(1, 1440)]
    public int ZeroPointsMinStdDevMinutes { get; set; } = 90;
}

/// <summary>Score d'habitudes (0-100, informatif) : MaxScore moins les pénalités, planché à 0.</summary>
public sealed class HabitScoringOptions
{
    [Range(0, 1000)]
    public decimal MaxScore { get; set; } = 100;

    /// <summary>Caféine strictement après cette heure → pénalité. Une caféine avant cette heure n'est pas pénalisée.</summary>
    public TimeOnly CaffeineCutoff { get; set; } = new(14, 0);

    [Range(0, 1000)]
    public decimal CaffeinePenalty { get; set; } = 15;

    [Range(0, 1000)]
    public decimal AlcoholPenaltyPerDrink { get; set; } = 5;

    [Range(0, 1000)]
    public decimal AlcoholMaxPenalty { get; set; } = 25;

    /// <summary>Écran avant le coucher de ScreenModerateMinMinutes à ScreenModerateMaxMinutes (inclus) → pénalité modérée.</summary>
    [Range(0, 1440)]
    public int ScreenModerateMinMinutes { get; set; } = 30;

    [Range(0, 1440)]
    public int ScreenModerateMaxMinutes { get; set; } = 60;

    [Range(0, 1000)]
    public decimal ScreenModeratePenalty { get; set; } = 8;

    /// <summary>Écran au-delà de ScreenModerateMaxMinutes → pénalité forte.</summary>
    [Range(0, 1000)]
    public decimal ScreenHighPenalty { get; set; } = 15;

    /// <summary>Niveau de stress sans pénalité (bas de l'échelle 1-10).</summary>
    [Range(0, 10)]
    public int StressBaselineLevel { get; set; } = 1;

    /// <summary>Pénalité par niveau au-dessus de StressBaselineLevel : −(niveau − StressBaselineLevel) × valeur.</summary>
    [Range(0, 1000)]
    public decimal StressPenaltyPerLevel { get; set; } = 2;

    /// <summary>Sieste strictement plus longue que cette durée → pénalité.</summary>
    [Range(0, 1440)]
    public int NapMaxMinutes { get; set; } = 30;

    [Range(0, 1000)]
    public decimal NapPenalty { get; set; } = 10;

    /// <summary>Aucune minute d'exercice → pénalité.</summary>
    [Range(0, 1000)]
    public decimal NoExercisePenalty { get; set; } = 10;
}
