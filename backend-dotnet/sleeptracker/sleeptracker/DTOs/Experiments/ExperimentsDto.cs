// DTOs/Experiments/ExperimentsDto.cs — expériences personnelles (évolution #56) : catalogue et expérience retenue,
// avec la comparaison avant / pendant du Score de sommeil, déjà calculée par IExperimentService.
using System.Text.Json.Serialization;

namespace sleeptracker.DTOs.Experiments;

public sealed record ExperimentsDto
{
    /// <summary>Expériences proposées, dans l'ordre d'affichage.</summary>
    public IReadOnlyList<ExperimentDefinitionDto> Catalog { get; init; } = [];

    /// <summary>Expérience en cours, ou la dernière terminée ou arrêtée ; null si l'utilisateur n'en a jamais commencé.</summary>
    public CurrentExperimentDto? Current { get; init; }

    /// <summary>Nuits notées nécessaires de chaque côté pour comparer les moyennes.</summary>
    public int MinimumNights { get; init; }

    /// <summary>Longueur de la période de référence, en jours, qui se termine le jour du lancement.</summary>
    public int ReferenceDays { get; init; }
}

/// <summary>Une expérience du catalogue ; les textes sont traduits par le client à partir de <see cref="Key"/>.</summary>
public sealed record ExperimentDefinitionDto(string Key, int DurationNights);

/// <summary>Sérialisé en texte (« InProgress », « Completed », « Stopped ») pour le client React.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ExperimentStatus>))]
public enum ExperimentStatus
{
    /// <summary>Toutes les nuits prévues ne sont pas encore passées.</summary>
    InProgress,
    /// <summary>La dernière nuit prévue est passée.</summary>
    Completed,
    /// <summary>Arrêtée par l'utilisateur avant la fin prévue.</summary>
    Stopped
}

public sealed record CurrentExperimentDto
{
    public string Key { get; init; } = string.Empty;
    public ExperimentStatus Status { get; init; }
    public DateOnly StartDate { get; init; }
    public DateOnly? StoppedOn { get; init; }
    public int DurationNights { get; init; }

    /// <summary>Nuits de l'expérience déjà arrivées (0 le jour du lancement, au plus DurationNights).</summary>
    public int NightsElapsed { get; init; }

    /// <summary>Première et dernière nuit prévues (date de réveil, comme SleepEntry.Date).</summary>
    public DateOnly FirstNight { get; init; }
    public DateOnly LastNight { get; init; }

    /// <summary>Score moyen sur la période de référence (avant le lancement).</summary>
    public ScoreAverageDto Before { get; init; } = new(default, default, 0, null);

    /// <summary>Score moyen sur les nuits de l'expérience passées jusqu'ici (ou jusqu'à l'arrêt).</summary>
    public ScoreAverageDto During { get; init; } = new(default, default, 0, null);

    /// <summary>During − Before, en points ; null s'il manque des nuits d'un côté (voir MinimumNights).</summary>
    public int? Difference { get; init; }

    /// <summary>Journées d'habitudes saisies entre le lendemain du lancement et la veille de la dernière nuit écoulée, et celles qui respectent la consigne.</summary>
    public int HabitDays { get; init; }
    public int HabitDaysFollowed { get; init; }
}

/// <summary>Moyenne des TotalScore des nuits notées de <see cref="From"/> à <see cref="To"/> (incluses).</summary>
/// <remarks>Période vide (To avant From) quand l'expérience vient de commencer ou a été arrêtée le jour même.</remarks>
public sealed record ScoreAverageDto(DateOnly From, DateOnly To, int Nights, int? AverageScore);
