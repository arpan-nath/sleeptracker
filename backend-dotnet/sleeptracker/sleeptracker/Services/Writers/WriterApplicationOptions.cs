namespace sleeptracker.Services.Writers;
public sealed class WriterApplicationOptions
{
    public const string Section = "WriterApplications";
    public int MaxCvSizeMb { get; set; } = 5;
    /// <summary>Délai, en jours, entre un refus et une nouvelle candidature (#65, décision #51).</summary>
    public int ReapplyDelayDays { get; set; } = 14;
    /// <summary>Nombre maximal de candidatures par compte, refusées comprises.</summary>
    public int MaxApplications { get; set; } = 5;
    public long MaxCvBytes => (long)MaxCvSizeMb * 1024 * 1024;
}
