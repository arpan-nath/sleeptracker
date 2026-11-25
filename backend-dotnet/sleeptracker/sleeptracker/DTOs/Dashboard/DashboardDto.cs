// DTOs/Dashboard/DashboardDto.cs — tout ce qu'affiche /Dashboard, déjà calculé par IDashboardService.
// Heures de coucher et de lever « en minutes depuis 18 h » (même convention que la régularité du score),
// pour que 23 h et 1 h restent proches.
namespace sleeptracker.DTOs.Dashboard;

public sealed record DashboardDto
{
    /// <summary>Nombre de jours affichés (7, 30 ou 90), se terminant à <see cref="Today"/> inclus.</summary>
    public int Period { get; init; }
    /// <summary>« Aujourd'hui » dans le fuseau de l'utilisateur.</summary>
    public DateOnly Today { get; init; }

    /// <summary>Nuits enregistrées, toutes périodes confondues (0 = état vide).</summary>
    public int TotalNights { get; init; }
    public DateOnly? LastNightDate { get; init; }

    /// <summary>Score de la nuit la plus récente qui en a un ; null s'il n'y en a aucun.</summary>
    public LatestScoreDto? LatestScore { get; init; }
    /// <summary>Score d'habitudes de la journée la plus récente qui en a un ; null s'il n'y en a aucun.</summary>
    public LatestHabitScoreDto? LatestHabitScore { get; init; }

    public PeriodSummaryDto Summary { get; init; } = new();
    /// <summary>Nuits de la période, de la plus ancienne à la plus récente (graphiques).</summary>
    public IReadOnlyList<DashboardNightDto> Nights { get; init; } = [];
    /// <summary>Cinq nuits les plus récentes, toutes périodes confondues.</summary>
    public IReadOnlyList<DashboardNightDto> RecentNights { get; init; } = [];

    public decimal TargetSleepHours { get; init; }
    public int TargetSleepMinutes { get; init; }
    public string? Goal { get; init; }
    public int CreditBalance { get; init; }
    /// <summary>Jours de la fenêtre de régularité du barème (Routine.WindowDays).</summary>
    public int RoutineWindowDays { get; init; }
    /// <summary>Heure de début de la « journée » de la régularité (Routine.DayStartHour).</summary>
    public int DayStartHour { get; init; }
}

/// <summary>Décomposition du dernier score. Les parts de la qualité viennent du détail enregistré (ComponentsJson).</summary>
public sealed record LatestScoreDto(
    DateOnly Date,
    int TotalScore,
    int DurationScore,
    int QualityScore,
    int RoutineScore,
    decimal? SubjectivePoints,
    decimal? EfficiencyPoints,
    decimal? RefreshmentPoints);

public sealed record LatestHabitScoreDto(DateOnly Date, int HabitScore);

/// <summary>Moyennes et régularité des nuits de la période ; null quand la période n'a aucune nuit.</summary>
public sealed record PeriodSummaryDto
{
    public int Nights { get; init; }
    public int? AverageSleepMinutes { get; init; }
    /// <summary>Durée moyenne − objectif (négatif = sous l'objectif).</summary>
    public int? AverageGapMinutes { get; init; }
    public decimal? AverageQuality { get; init; }
    /// <summary>Moyenne des nuits qui ont un score.</summary>
    public int? AverageScore { get; init; }
    public int? BedtimeMeanMinutes { get; init; }
    public int? WakeTimeMeanMinutes { get; init; }
    /// <summary>Écart-type (population) des heures de coucher, en minutes.</summary>
    public int? BedtimeStdDevMinutes { get; init; }
    public int? WakeTimeStdDevMinutes { get; init; }
}

public sealed record DashboardNightDto(
    int Id,
    DateOnly Date,
    TimeOnly Bedtime,
    TimeOnly WakeTime,
    int BedtimeMinutes,
    int WakeTimeMinutes,
    int ActualSleepMinutes,
    int QualityRating,
    int? TotalScore);
