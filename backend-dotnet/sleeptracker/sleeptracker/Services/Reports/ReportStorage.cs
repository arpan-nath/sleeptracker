// Services/Reports/ReportStorage.cs — fichiers PDF des rapports, rangés hors de wwwroot.
// Report.PdfPath ne garde que le nom du fichier (généré par l'app) : un chemin enregistré ne peut pas sortir du dossier.
// Le fichier est la version du PDF dans la langue de la demande : il marque le rapport « terminé » et sert de repli
// quand le PDF ne peut pas être rendu à nouveau dans la langue courante (ReportPdfSource, issue #104).
using Microsoft.Extensions.Options;

namespace sleeptracker.Services.Reports;

public interface IReportStorage
{
    /// <summary>Enregistre le PDF et retourne le nom à garder dans Report.PdfPath.</summary>
    Task<string> SaveAsync(int reportId, byte[] content, CancellationToken cancellationToken = default);

    /// <summary>Contenu du PDF, ou null si le fichier n'existe plus.</summary>
    Task<byte[]?> ReadAsync(string fileName, CancellationToken cancellationToken = default);

    void Delete(string fileName);
}

public sealed class FileReportStorage(IOptions<ReportOptions> options, IHostEnvironment environment) : IReportStorage
{
    private string Directory => string.IsNullOrWhiteSpace(options.Value.StorageDirectory)
        ? Path.Combine(environment.ContentRootPath, "App_Data", "reports")
        : options.Value.StorageDirectory;

    public async Task<string> SaveAsync(int reportId, byte[] content, CancellationToken cancellationToken = default)
    {
        System.IO.Directory.CreateDirectory(Directory);
        // Nom imprévisible : connaître l'identifiant d'un rapport ne donne pas le nom de son fichier
        var fileName = $"report-{reportId}-{Guid.NewGuid():N}.pdf";
        await File.WriteAllBytesAsync(PathOf(fileName), content, cancellationToken);
        return fileName;
    }

    public async Task<byte[]?> ReadAsync(string fileName, CancellationToken cancellationToken = default)
    {
        var path = PathOf(fileName);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, cancellationToken) : null;
    }

    public void Delete(string fileName)
    {
        var path = PathOf(fileName);
        if (File.Exists(path)) File.Delete(path);
    }

    private string PathOf(string fileName)
    {
        // Seul un nom simple est accepté (aucun dossier, aucun « .. »)
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName)
            throw new ArgumentException("Nom de fichier de rapport invalide.", nameof(fileName));
        return Path.Combine(Directory, fileName);
    }
}
