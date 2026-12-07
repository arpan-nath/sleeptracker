namespace sleeptracker.DTOs.Writers;

/// <summary>Informations personnelles visibles par le candidat dans son propre espace.</summary>
public sealed record WriterApplicationMineResponse(
    bool IsWriter,
    int MaxCvSizeMb,
    WriterApplicationMineDto? Application,
    WriterApplicationEligibilityMineDto Eligibility);

public sealed record WriterApplicationMineDto(string Status, DateTime SubmittedAt, string? RejectionReason);

public sealed record WriterApplicationEligibilityMineDto(
    int Count,
    int Remaining,
    DateTime? ReapplyAt,
    string? Blocker,
    int Max);
