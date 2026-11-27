namespace sleeptracker.Services;

/// <summary>Périodes du tableau de bord, partagées par les services et les interfaces.</summary>
public static class DashboardPeriods
{
    public const int Default = 7;
    public static IReadOnlyList<int> Allowed { get; } = Array.AsReadOnly(new[] { 7, 30, 90 });

    public static int Normalize(int period) => Allowed.Contains(period) ? period : Default;
}
