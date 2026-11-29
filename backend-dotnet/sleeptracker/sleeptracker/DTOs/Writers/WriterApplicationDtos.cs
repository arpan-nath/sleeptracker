using sleeptracker.Enums;
namespace sleeptracker.DTOs.Writers;
public sealed record WriterApplicationDto(int Id, string UserId, string Email, string Motivation,
    WriterApplicationStatus Status, DateTime SubmittedAt, DateTime? DecidedAt, string? RejectionReason);
public sealed record WriterApplicationPageDto(IReadOnlyList<WriterApplicationDto> Applications, int Page, int PageCount);
public enum WriterApplicationResult { Saved, AlreadySubmitted, AlreadyWriter, NotFound, Forbidden, InvalidInput, AlreadyDecided }
