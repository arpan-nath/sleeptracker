using sleeptracker.Enums;

namespace sleeptracker.DTOs.Support;

/// <summary>Ligne d'une liste de demandes (utilisateur ou support).</summary>
/// <param name="Unread">Réponse du support non lue par l'utilisateur.</param>
/// <param name="Preview">Début du premier message.</param>
/// <param name="Email">Courriel du demandeur (liste du support seulement).</param>
public sealed record SupportRequestSummaryDto(int Id, SupportTopic Topic, SupportRequestStatus Status, DateTime CreatedAt,
    DateTime UpdatedAt, bool Unread, string Preview, string? Email = null);

public sealed record SupportPageDto(IReadOnlyList<SupportRequestSummaryDto> Requests, int Page, int PageCount);

/// <summary>File du support : demandes d'un statut et nombre de demandes par statut.</summary>
public sealed record SupportQueueDto(IReadOnlyList<SupportRequestSummaryDto> Requests, int Page, int PageCount,
    SupportRequestStatus Status, int OpenCount, int AwaitingUserCount, int ResolvedCount);

/// <param name="StaffEmail">Membre du support qui a répondu : seulement dans l'administration.</param>
public sealed record SupportMessageDto(int Id, bool FromSupport, string Body, DateTime CreatedAt, string? StaffEmail = null);

/// <summary>Rapport joint à une demande (période couverte).</summary>
public sealed record SupportReportDto(int Id, DateOnly Start, DateOnly End);

/// <param name="ReportId">Rapport joint à l'ouverture ; <paramref name="Report"/> est null s'il a été supprimé depuis.</param>
public sealed record SupportThreadDto(int Id, string UserId, string Email, SupportTopic Topic, SupportRequestStatus Status,
    DateTime CreatedAt, DateTime? ResolvedAt, int? ReportId, SupportReportDto? Report, IReadOnlyList<SupportMessageDto> Messages);

public enum SupportResult { Saved, NotFound, Forbidden, InvalidInput, Resolved }
