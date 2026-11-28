// Services/Reports/Pdf/IReportPdfRenderer.cs — met en page le PDF d'un rapport. Seul Services/Reports/Pdf dépend
// de QuestPDF (test d'architecture).
namespace sleeptracker.Services.Reports.Pdf;

public interface IReportPdfRenderer
{
    byte[] Render(ReportPdfModel model);
}
