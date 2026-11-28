// Services/Reports/ReportOptions.cs — section « Reports » : où ranger les PDF générés.
namespace sleeptracker.Services.Reports;

public sealed class ReportOptions
{
    public const string SectionName = "Reports";

    /// <summary>Plage maximale d'un rapport, en jours (la plus longue période du tableau de bord).</summary>
    public const int MaxRangeDays = 90;

    /// <summary>
    /// Dossier des PDF, hors de wwwroot (jamais servi directement : le téléchargement vérifie le propriétaire).
    /// Vide : « App_Data/reports » dans le dossier de l'app. En conteneur, un volume (voir documentation/deploiement.md).
    /// </summary>
    public string StorageDirectory { get; set; } = string.Empty;
}
