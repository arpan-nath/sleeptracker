// DTOs/Reports/ReportDtos.cs — contrats des rapports premium (cahier des charges 4.F et 4.I).
// ReportScoresDto est enregistré tel quel dans Report.ScoresJson, StoredReportText dans Report.RecommendationsJson.
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Habits;

namespace sleeptracker.DTOs.Reports;

public static class ReportJson
{
    /// <summary>camelCase, accents gardés tels quels : même format que SleepScore.ComponentsJson.</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };
}

public enum ReportRequestStatus
{
    /// <summary>Rapport créé (en cours) et génération mise en file.</summary>
    Queued,
    /// <summary>Plage invalide : voir les erreurs par champ.</summary>
    InvalidRange,
    /// <summary>Aucune nuit enregistrée dans la plage : rien à analyser, aucun crédit utilisé.</summary>
    NoNights,
    /// <summary>Solde (moins les rapports déjà en cours) inférieur à 1 crédit.</summary>
    InsufficientCredits,
    /// <summary>Un rapport sur la même plage est déjà en cours (double clic, second onglet).</summary>
    AlreadyPending,
    /// <summary>Aucun rédacteur IA n'est configuré : la génération est refusée sans débit.</summary>
    Unavailable
}

public enum ReportEmailStatus
{
    /// <summary>Envoi mis en file, à l'adresse du compte.</summary>
    Queued,
    /// <summary>Rapport inexistant, en cours ou d'un autre utilisateur.</summary>
    NotFound,
    /// <summary>Aucun serveur SMTP configuré : rien n'est envoyé.</summary>
    Unavailable
}

public sealed record ReportRequestResult(ReportRequestStatus Status, int? ReportId, IReadOnlyList<FieldError> Errors)
{
    public static implicit operator ReportRequestResult(ReportRequestStatus status) => new(status, null, []);
}

/// <summary>Chiffres du rapport, tous calculés par l'app (jamais par l'IA).</summary>
public sealed record ReportScoresDto
{
    public const int NightlyHabitScoresVersion = 2;
    public int Version { get; init; } = 1;
    public DateOnly Start { get; init; }
    public DateOnly End { get; init; }
    /// <summary>Nuits enregistrées dans la plage.</summary>
    public int Nights { get; init; }
    /// <summary>Nuits qui ont un Score de Sommeil (les moyennes de score portent sur elles seules).</summary>
    public int ScoredNights { get; init; }
    public int? AverageScore { get; init; }
    public decimal? AverageDurationScore { get; init; }
    public decimal? AverageQualityScore { get; init; }
    public decimal? AverageRoutineScore { get; init; }
    public decimal? AverageSubjectivePoints { get; init; }
    public decimal? AverageEfficiencyPoints { get; init; }
    public decimal? AverageRefreshmentPoints { get; init; }
    public int AverageSleepMinutes { get; init; }
    public int TargetSleepMinutes { get; init; }
    /// <summary>Durée moyenne − objectif (négatif = sous l'objectif).</summary>
    public int AverageGapMinutes { get; init; }
    /// <summary>Qualité ressentie moyenne (1 à 10).</summary>
    public decimal AverageQuality { get; init; }
    /// <summary>Écart-type (population) des heures de coucher et de lever de la plage, en minutes.</summary>
    public int BedtimeStdDevMinutes { get; init; }
    public int WakeTimeStdDevMinutes { get; init; }
    public IReadOnlyList<ReportNightDto> NightList { get; init; } = [];

    /// <summary>
    /// Liens habitudes → score sur les nuits de la plage (évolution #55) : chaque nuit est associée à la journée
    /// d'habitudes de la veille. Null dans les rapports générés avant cette évolution.
    /// </summary>
    public HabitLinksDto? HabitLinks { get; init; }

    /// <summary>Score d’habitudes sur les jours saisis dans la plage. Absent des rapports plus anciens.</summary>
    public ReportHabitScoreDto? HabitScore { get; init; }
}

public sealed record ReportHabitScoreDto(int ScoredDays, decimal? AverageScore);

public sealed record ReportNightDto(DateOnly Date, TimeOnly Bedtime, TimeOnly WakeTime, int SleepMinutes, int QualityRating, int? Score)
{
    public DateOnly? DisplayBedtimeDate { get; init; }
    public DateOnly? DisplayWakeDate { get; init; }
    public int? PreviousHabitScore { get; init; }
}

/// <summary>Texte rédigé à partir des chiffres : résumé et recommandations.</summary>
public sealed record ReportRecommendationsDto(string Source, string Summary, IReadOnlyList<ReportRecommendationDto> Items)
{
    /// <summary>Texte de démonstration produit sans IA (aucun fournisseur choisi, issue #51).</summary>
    public const string DemoSource = "demo";

    public const int MaxSummaryLength = 1500;
    public const int MaxItems = 5;
    public const int MaxTitleLength = 120;
    public const int MaxTextLength = 600;

    /// <summary>Réponse exploitable : texte présent, nombre et longueurs bornés. Sinon la génération échoue sans débit.</summary>
    public bool IsValid() =>
        !string.IsNullOrWhiteSpace(Source)
        && !string.IsNullOrWhiteSpace(Summary) && Summary.Length <= MaxSummaryLength
        && Items is { Count: > 0 and <= MaxItems }
        && Items.All(i => i is not null
                          && !string.IsNullOrWhiteSpace(i.Title) && i.Title.Length <= MaxTitleLength
                          && !string.IsNullOrWhiteSpace(i.Text) && i.Text.Length <= MaxTextLength);

    /// <summary>
    /// Vrai si le résumé a été reconstitué par SleepTrack à partir des chiffres, faute de texte de l'IA dans la langue
    /// courante (rapport IA lu dans une autre langue que celle de sa génération, issue #104). Les conseils restent
    /// ceux de l'IA, traduits.
    /// </summary>
    public bool SummaryFromScores { get; init; }
}

public sealed record ReportRecommendationDto(string Title, string Text);

/// <summary>
/// Format de Report.RecommendationsJson (issue #104). Source, Summary et Items : texte de la langue de la demande,
/// seuls champs des rapports plus anciens. Language : langue de la demande (fr, en, es). Translations : texte par
/// langue obtenue à la génération, langue de la demande comprise. Absents (null) dans les rapports plus anciens.
/// </summary>
public sealed record StoredReportText
{
    public string Source { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<ReportRecommendationDto> Items { get; init; } = [];
    public string? Language { get; init; }
    public IReadOnlyDictionary<string, StoredReportTranslation>? Translations { get; init; }
}

/// <summary>Résumé et conseils d'un rapport dans une langue.</summary>
public sealed record StoredReportTranslation(string Summary, IReadOnlyList<ReportRecommendationDto> Items);

/// <summary>Une ligne de « Mes rapports ». En cours tant que le PDF n'existe pas.</summary>
public sealed record ReportListItemDto(int Id, DateOnly Start, DateOnly End, DateTime CreatedAt, bool IsPending, int? Nights, int? AverageScore);

/// <summary>Rapport terminé, tel qu'affiché par la page.</summary>
public sealed record ReportDetailDto(int Id, DateTime CreatedAt, ReportScoresDto Scores, ReportRecommendationsDto Recommendations);

public sealed record ReportsPageDto
{
    public int CreditBalance { get; init; }
    /// <summary>Crédits encore utilisables : solde moins les rapports en cours (réservés).</summary>
    public int AvailableCredits { get; init; }
    /// <summary>« Aujourd'hui » pour l'utilisateur : date maximale d'une plage.</summary>
    public DateOnly Today { get; init; }
    /// <summary>Date de la nuit la plus récente, pour proposer une plage qui finit sur une nuit enregistrée.</summary>
    public DateOnly? LastNightDate { get; init; }
    public bool GenerationAvailable { get; init; }
    /// <summary>Faux sans serveur SMTP : le bouton « Envoyer par courriel » n'est pas proposé.</summary>
    public bool EmailAvailable { get; init; }
    /// <summary>Adresse du compte, masquée (« a•••@exemple.com »).</summary>
    public string? MaskedEmail { get; init; }
    public bool WeeklySummarySubscribed { get; init; }
    public IReadOnlyList<ReportListItemDto> Reports { get; init; } = [];
    public ReportDetailDto? Selected { get; init; }
}

public sealed record ReportFileDto(byte[] Content, string FileName);
