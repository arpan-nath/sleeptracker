namespace sleeptracker.Services.Writers;
public sealed class WriterApplicationOptions
{
    public const string Section = "WriterApplications";
    public int MaxCvSizeMb { get; set; } = 5;
    public long MaxCvBytes => (long)MaxCvSizeMb * 1024 * 1024;
}
