// Services/Reports/Pdf/QuestPdfReportRenderer.cs — PDF d'un rapport avec QuestPDF (suggestion du client, cahier des
// charges 7). Licence Community de QuestPDF (gratuite sous conditions de revenus, voir documentation/rapports.md).
// Polices Inter et Fraunces intégrées à l'app (Assets/Fonts, licence OFL) : le PDF a la même typographie que l'app,
// sans dépendre des polices installées sur le serveur ou dans l'image Docker.
using System.Reflection;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace sleeptracker.Services.Reports.Pdf;

public sealed class QuestPdfReportRenderer : IReportPdfRenderer
{
    private const string Font = "Inter";
    private const string BrandFont = "Fraunces";

    // Couleurs du thème clair de wwwroot/css/variables.css (un PDF n'a pas de thème sombre)
    private const string Ink = "#2d3748";             // --bs-body-color
    private const string Muted = "#4a5568";           // --st-muted
    private const string BrandStrong = "#b04524";     // --st-brand-strong
    private const string Data = "#7c5cdb";            // --st-data
    private const string Track = "#ece8f1";           // --st-track
    private const string Line = "#e9e6ef";            // --bs-border-color
    private const string Soft = "#f5f3ff";            // --st-soft

    private static readonly Lazy<bool> Setup = new(() =>
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = false;
        var assembly = typeof(QuestPdfReportRenderer).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)))
        {
            using var stream = assembly.GetManifestResourceStream(name)
                               ?? throw new InvalidOperationException($"Police introuvable : {name}.");
            QuestPDF.Drawing.FontManager.RegisterFontFromStream(stream);
        }
        return true;
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    internal static void EnsureFonts() => _ = Setup.Value;

    public byte[] Render(ReportPdfModel model)
    {
        _ = Setup.Value;
        return Document.Create(document => document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(s => s.FontFamily(Font).FontSize(10).FontColor(Ink).LineHeight(1.35f));

                page.Header().PaddingBottom(14).Column(header =>
                {
                    header.Item().Text(model.Brand).FontFamily(BrandFont).FontSize(12).FontColor(BrandStrong).Bold();
                    header.Item().PaddingTop(6).Text(model.Title).FontFamily(BrandFont).FontSize(20).Bold();
                    header.Item().Text(model.Meta).FontColor(Muted);
                });

                page.Content().Column(content =>
                {
                    content.Spacing(16);
                    content.Item().Row(row =>
                    {
                        row.Spacing(10);
                        foreach (var kpi in model.Kpis)
                        {
                            row.RelativeItem().Background(Soft).Padding(10).Column(c =>
                            {
                                c.Item().Text(kpi.Label).FontColor(Muted).FontSize(9);
                                c.Item().Text(kpi.Value).FontSize(16).Bold();
                            });
                        }
                    });

                    content.Item().Column(parts =>
                    {
                        parts.Spacing(8);
                        parts.Item().Text(model.PartsTitle).FontSize(12).SemiBold();
                        foreach (var part in model.Parts)
                        {
                            parts.Item().Column(p =>
                            {
                                p.Item().Row(r =>
                                {
                                    r.RelativeItem().Text(part.Label).SemiBold();
                                    r.AutoItem().Text(part.Value).SemiBold();
                                });
                                p.Item().PaddingTop(3).Height(5).Element(bar => Meter(bar, part.Ratio));
                                if (part.Detail is not null)
                                    p.Item().PaddingTop(2).Text(part.Detail).FontColor(Muted).FontSize(9);
                            });
                        }
                        parts.Item().Text(model.PartsNote).FontColor(Muted).FontSize(9);
                    });

                    if (model.Habits is { } habits)
                    {
                        // Titre gardé avec au moins une ligne
                        content.Item().EnsureSpace(90).Column(h =>
                        {
                            h.Spacing(6);
                            h.Item().Text(habits.Title).FontSize(12).SemiBold();
                            if (habits.Score is { } score)
                                h.Item().Text(score).SemiBold();
                            h.Item().Text(habits.Note).FontColor(Muted).FontSize(9);
                            if (habits.Empty is not null)
                                h.Item().Text(habits.Empty).FontColor(Muted);
                            foreach (var row in habits.Rows)
                            {
                                h.Item().ShowEntire().Background(Soft).PaddingVertical(6).PaddingHorizontal(10).Column(c =>
                                {
                                    c.Item().Row(r =>
                                    {
                                        r.RelativeItem().Text(row.Label).SemiBold();
                                        r.AutoItem().Text(row.Difference).Bold();
                                    });
                                    c.Item().Text(row.Figures).FontColor(Muted).FontSize(9);
                                });
                            }
                            if (habits.Suggestion is { } suggestion)
                                h.Item().Text(suggestion);
                        });
                    }

                    content.Item().Column(nights =>
                    {
                        nights.Spacing(6);
                        nights.Item().Text(model.NightsTitle).FontSize(12).SemiBold();
                        nights.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(1.65f);
                                for (var i = 1; i < model.NightHeaders.Count - 1; i++) columns.RelativeColumn();
                                columns.RelativeColumn(1.65f);
                            });
                            table.Header(h =>
                            {
                                for (var i = 0; i < model.NightHeaders.Count; i++)
                                    Cell(h.Cell(), i).Text(model.NightHeaders[i]).FontColor(Muted).FontSize(9).SemiBold();
                            });
                            foreach (var cells in model.NightRows)
                                for (var i = 0; i < cells.Count; i++)
                                    Cell(table.Cell(), i).Text(cells[i]);
                        });
                    });

                    // Résumé et recommandations : pas de titre seul en bas de page (bloc reporté s'il reste moins de 220 pt)
                    content.Item().EnsureSpace(220).Background(Soft).Padding(14).Column(advice =>
                    {
                        advice.Spacing(8);
                        advice.Item().Text(model.AdviceTitle).FontSize(12).SemiBold();
                        advice.Item().Text(model.AdviceSource).FontColor(Muted).FontSize(9);
                        advice.Item().Text(model.Summary);
                        for (var i = 0; i < model.Advice.Count; i++)
                        {
                            var item = model.Advice[i];
                            advice.Item().Row(r =>
                            {
                                r.ConstantItem(16).Text($"{i + 1}.").SemiBold();
                                r.RelativeItem().Text(t =>
                                {
                                    t.Span(item.Title).SemiBold();
                                    t.Span(" " + item.Text);
                                });
                            });
                        }
                    });

                    content.Item().Text(model.Disclaimer).FontColor(Muted).FontSize(9).Italic();
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontColor(Muted).FontSize(8));
                    t.Span(model.Footer + " · ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            }))
            .WithMetadata(new DocumentMetadata
            {
                Title = model.Title, Author = model.Brand, Language = model.Language,
                // Date du rapport, pas l'heure du rendu : chaque lecture du même rapport donne les mêmes octets
                CreationDate = DocumentDate(model.CreatedAt), ModifiedDate = DocumentDate(model.CreatedAt),
            })
            .GeneratePdf();
    }

    private static DateTimeOffset DocumentDate(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Unspecified), TimeSpan.Zero);

    private static IContainer Cell(IContainer cell, int column)
    {
        var padded = cell.BorderBottom(0.5f).BorderColor(Line).PaddingVertical(4).PaddingHorizontal(3);
        return column == 0 ? padded : padded.AlignRight();
    }

    private static void Meter(IContainer bar, decimal? ratio)
    {
        var value = (float)Math.Clamp(ratio ?? 0m, 0m, 1m);
        bar.Row(row =>
        {
            if (value > 0) row.RelativeItem(value).Background(Data);
            if (value < 1) row.RelativeItem(1 - value).Background(Track);
        });
    }
}
