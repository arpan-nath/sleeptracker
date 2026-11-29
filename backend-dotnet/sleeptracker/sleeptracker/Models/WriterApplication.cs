using sleeptracker.Enums;
namespace sleeptracker.Models;

public sealed class WriterApplication
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    public string Motivation { get; set; } = "";
    // Le contenu privé est effacé atomiquement lors de la décision, jamais exposé par un DTO.
    public byte[]? CvContent { get; set; }
    public WriterApplicationStatus Status { get; set; }
    public DateTime SubmittedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? ReviewedByUserId { get; set; }
    public AppUser? ReviewedByUser { get; set; }
    public string? RejectionReason { get; set; }
}
