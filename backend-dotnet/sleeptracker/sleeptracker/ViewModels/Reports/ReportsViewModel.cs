// ViewModels/Reports/ReportsViewModel.cs — page « Mes rapports » : données du service et formulaire « Nouveau rapport ».
using System.ComponentModel.DataAnnotations;
using sleeptracker.DTOs.Reports;

namespace sleeptracker.Models.ViewModels.Reports;

public sealed record ReportsViewModel(ReportsPageDto Page, ReportRequestForm Form, string? Status)
{
    /// <summary>Plage proposée : les 7 derniers jours jusqu'à la dernière nuit (ou aujourd'hui), si le formulaire est vide.</summary>
    public int? PreviewId { get; init; }
    public bool? PreviewReady { get; init; }

    public static ReportsViewModel From(ReportsPageDto page, ReportRequestForm form, string? status)
    {
        if (form.DateRangeStart is null && form.DateRangeEnd is null)
        {
            var end = page.LastNightDate is { } last && last <= page.Today ? last : page.Today;
            form = new ReportRequestForm { DateRangeStart = end.AddDays(-6), DateRangeEnd = end };
        }
        return new ReportsViewModel(page, form, status);
    }
}

public sealed class ReportRequestForm
{
    [Display(Name = "From")]
    public DateOnly? DateRangeStart { get; set; }

    [Display(Name = "To")]
    public DateOnly? DateRangeEnd { get; set; }
}
