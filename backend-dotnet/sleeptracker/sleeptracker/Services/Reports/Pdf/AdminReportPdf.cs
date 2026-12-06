using Microsoft.Extensions.Localization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using sleeptracker.DTOs.Admin;
using sleeptracker.Services.Admin.Ai;

namespace sleeptracker.Services.Reports.Pdf;

public sealed class AdminReportPdf(IStringLocalizer<SharedResource> text)
{
    private static readonly IReadOnlyDictionary<string,string> SectionLabels = new Dictionary<string,string> {
        ["accounts"]="Accounts and applications",["reports"]="Reports",["credits"]="Credits",["articles"]="Articles",["equipment"]="Equipment" };
    private static readonly IReadOnlyDictionary<string,string> FactLabels = new Dictionary<string,string> {
        ["All registered accounts"]="Total registered accounts",["Suspended accounts"]="Suspended accounts",
        ["Pending writer applications"]="Pending writer applications",["All completed reports"]="Total completed reports",
        ["All purchased credits"]="Total purchased credits",["Pending articles"]="Pending articles",
        ["Published articles"]="Published articles",["Catalog products"]="Catalog products",["All affiliate clicks"]="Lifetime affiliate clicks" };
    public byte[] Render(AdminSummaryResult report)
    {
        QuestPdfReportRenderer.EnsureFonts();
        return Document.Create(doc=>doc.Page(page=> {
            page.Size(PageSizes.A4); page.Margin(36);
            page.DefaultTextStyle(s=>s.FontFamily("Inter").FontSize(10).LineHeight(1.4f));
            page.Header().PaddingBottom(16).Column(header=> {
                header.Item().Text("SleepTrack").FontFamily("Fraunces").FontSize(18).Bold();
                header.Item().Text(text["Administrative AI report"].Value).FontSize(15).SemiBold();
                header.Item().Text($"{text["Analyzed period"]} : {report.Data.From:yyyy-MM-dd} — {report.Data.To:yyyy-MM-dd} (UTC)");
                header.Item().Text(text["StatisticsComparisonMode." + report.Data.ComparisonMode].Value);
                if (report.Data.ComparisonMode != StatisticsComparisonMode.None && report.Data.Metrics.Count > 0)
                    header.Item().Text($"{text["Reference period"]} : {report.Data.PreviousFrom:yyyy-MM-dd} — {report.Data.PreviousTo:yyyy-MM-dd} (UTC)");
                header.Item().Text($"{text["Generated on"]} {report.GeneratedAt:yyyy-MM-dd HH:mm} (UTC)").FontSize(9);
            });
            page.Content().Column(body=> {
                body.Spacing(10);
                body.Item().Text(text["This report reflects its generation time. Refresh it to include recent changes."].Value);
                if(report.Data.Metrics.Any(m=>!m.CurrentComplete || (report.Data.ComparisonMode != StatisticsComparisonMode.None && !m.PreviousComplete)))
                    body.Item().Text(text["Some figures are incomplete. Comparisons for those metrics are unavailable."].Value);
                body.Item().Text(text["Period review"].Value).FontSize(13).SemiBold();
                body.Item().Text(report.Report.Overview);
                foreach(var section in report.Report.Sections)
                {
                    body.Item().PaddingTop(8).EnsureSpace(110).Column(part=> {
                        part.Spacing(6);
                        part.Item().Text(text[SectionLabels[section.Key]].Value).FontSize(13).SemiBold();
                        foreach(var fact in report.Data.Sections?.FirstOrDefault(s=>s.Key==section.Key)?.CurrentState ?? [])
                            part.Item().Text($"{text[FactLabels[fact.Label]]} : {fact.Value:N0}").FontSize(9);
                        part.Item().Text(section.Assessment);
                        part.Item().Text(t=> {t.Span(text["Items to review"].Value+" : ").SemiBold();t.Span(section.Attention);});
                    });
                }
                if (report.Data.Today is { } today)
                {
                    body.Item().PaddingTop(8).EnsureSpace(110).Column(review => {
                        review.Spacing(6);
                        review.Item().Text(text["To review today"].Value).FontSize(13).SemiBold();
                        review.Item().Text($"{today.Date:yyyy-MM-dd} (UTC)");
                        review.Item().Text(text["Current queues and events recorded today (UTC), independent of the selected period. No action is taken automatically."].Value);
                        foreach (var item in today.Items)
                        {
                            review.Item().Text($"{text[AdminTodayItem.LabelKey(item.Key)]} : {item.Count:N0}");
                            if (item.OldestPendingDays is { } days)
                                review.Item().Text(text["Oldest pending application: {0} days.", days].Value);
                            else if (item.Key == "articles") review.Item().Text(text["Article waiting time is unavailable."].Value);
                        }
                        if (!string.IsNullOrWhiteSpace(report.Report.TodaySummary)) review.Item().Text(report.Report.TodaySummary);
                        else if (today.Items.Count == 0) review.Item().Text(text["No items identified in the tracked queues and authorized events."].Value);
                    });
                }
                body.Item().PaddingTop(8).EnsureSpace(50).Column(limits=> {
                    limits.Item().Text(text["Report limitations"].Value).FontSize(13).SemiBold();
                    limits.Item().Text(report.Report.Limitations);
                    limits.Item().PaddingTop(8).Text(text["AI-generated interpretation, not a verified explanation of the causes."].Value);
                });
            });
            page.Footer().AlignCenter().Text(t=> {t.CurrentPageNumber();t.Span(" / ");t.TotalPages();});
        })).GeneratePdf();
    }
}
