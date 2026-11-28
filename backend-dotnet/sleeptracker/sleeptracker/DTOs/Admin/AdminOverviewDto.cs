namespace sleeptracker.DTOs.Admin;

/// <summary>Totaux sur toute la base : comptes conservés, rapports enregistrés et crédits achetés.</summary>
public sealed record AdminOverviewDto(long Registrations, long GeneratedReports, long SoldCredits);
