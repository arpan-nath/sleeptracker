using sleeptracker.Enums;
namespace sleeptracker.DTOs.Writers;
/// <param name="Rank">Rang de la candidature pour ce compte (1 = première), pour situer les refus précédents (#65).</param>
public sealed record WriterApplicationDto(int Id, string UserId, string Email, string Motivation,
    WriterApplicationStatus Status, DateTime SubmittedAt, DateTime? DecidedAt, string? RejectionReason, int Rank = 1);
/// <summary>Ce qui empêche (ou non) une nouvelle candidature, pour la page membre (#65).</summary>
/// <param name="Blocker">Null si une candidature peut être déposée maintenant.</param>
/// <param name="ReapplyAt">Date (UTC) à partir de laquelle une nouvelle candidature est possible après un refus.</param>
/// <param name="Max">Limite configurée (MaxApplications), affichée à part du nombre déjà déposé.</param>
public sealed record WriterApplicationEligibilityDto(int Count, int Remaining, DateTime? ReapplyAt, WriterApplicationResult? Blocker, int Max = 0);
public sealed record WriterApplicationPageDto(IReadOnlyList<WriterApplicationDto> Applications, int Page, int PageCount, string Search = "", WriterApplicationStatus? Status = null);
public enum WriterApplicationResult { Saved, AlreadySubmitted, AlreadyWriter, NotFound, Forbidden, InvalidInput, AlreadyDecided, ReapplyTooSoon, LimitReached }
