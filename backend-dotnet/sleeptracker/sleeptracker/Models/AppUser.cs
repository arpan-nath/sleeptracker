using Microsoft.AspNetCore.Identity;
using sleeptracker.Enums;

namespace sleeptracker.Models;

public class AppUser : IdentityUser
{
    public DateOnly? DateOfBirth { get; set; }
    public string? Timezone { get; set; }
    public decimal? TargetSleepHours { get; set; }
    public string? Goal { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public AccountStatus Status { get; set; }
    // Le consentement vaut pour l'adresse choisie. Un changement d'adresse suspend les envois.
    public string? WeeklySummaryEmail { get; set; }
    public DateOnly? LastWeeklySummaryWeek { get; set; }

    public UserPreference? UserPreference { get; set; }

    public ICollection<SleepEntry> SleepEntries { get; set; } = new List<SleepEntry>();
    public ICollection<HabitEntry> HabitEntries { get; set; } = new List<HabitEntry>();
    public ICollection<SleepScore> SleepScores { get; set; } = new List<SleepScore>();
    public ICollection<Report> Reports { get; set; } = new List<Report>();
    public ICollection<CreditTransaction> CreditTransactions { get; set; } = new List<CreditTransaction>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();

    public ICollection<Article> Articles { get; set; } = new List<Article>();
    public ICollection<ArticleComment> ArticleComments { get; set; } = new List<ArticleComment>();
    public ICollection<ArticleLike> ArticleLikes { get; set; } = new List<ArticleLike>();

    public ICollection<EquipmentComment> EquipmentComments { get; set; } = new List<EquipmentComment>();
    public ICollection<EquipmentLike> EquipmentLikes { get; set; } = new List<EquipmentLike>();

    public ICollection<AuditLog> PerformedAuditLogs { get; set; } = new List<AuditLog>();
    public ICollection<AuditLog> AffectedAuditLogs { get; set; } = new List<AuditLog>();
}
