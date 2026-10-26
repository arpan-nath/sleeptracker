namespace sleeptracker.Models;

public class Report
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;
    public DateOnly DateRangeStart { get; set; }
    public DateOnly DateRangeEnd { get; set; }
    public string ScoresJson { get; set; } = string.Empty;
    public string RecommendationsJson { get; set; } = string.Empty;
    public string? PdfPath { get; set; }
    public DateTime CreatedAt { get; set; }
}
