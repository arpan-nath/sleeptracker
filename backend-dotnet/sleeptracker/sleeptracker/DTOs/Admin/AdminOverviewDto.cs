namespace sleeptracker.DTOs.Admin;

/// <summary>Compteurs opérationnels visibles selon les permissions de l'administrateur connecté.</summary>
public sealed record AdminOverviewQueuesDto(
    long? SuspendedAccounts = null,
    long? PendingArticles = null,
    long? PublishedArticles = null,
    long? PendingWriterApplications = null,
    long? EquipmentCount = null);

/// <summary>Totaux sur toute la base : comptes conservés, rapports enregistrés, crédits achetés et aperçus autorisés.</summary>
public sealed record AdminOverviewDto(
    long? Registrations,
    long? GeneratedReports,
    long? SoldCredits,
    AdminOverviewQueuesDto? Queues = null,
    IReadOnlyList<AdminAuditEntryDto>? RecentAudit = null,
    bool CanViewAudit = false,
    AdminStatisticsPanel? Statistics = null, bool HasManualTestData = false);
