using sleeptracker.Enums;

namespace sleeptracker.Models;

public class UserPreference
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;
    public string PreferredLanguage { get; set; } = string.Empty;
    public Theme Theme { get; set; }
    public bool AutomaticTheme { get; set; }
}
