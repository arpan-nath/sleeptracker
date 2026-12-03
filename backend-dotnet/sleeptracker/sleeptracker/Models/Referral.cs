namespace sleeptracker.Models;

public sealed class Referral
{
    public int Id { get; set; }
    public string ReferrerUserId { get; set; } = string.Empty;
    public string ReferredUserId { get; set; } = string.Empty;
    public DateOnly FirstEligibleDate { get; set; }
    public DateTime? RewardedAt { get; set; }
}
