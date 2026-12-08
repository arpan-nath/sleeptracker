// Areas/Identity/Pages/Account/Manage/SupportNew.cshtml.cs — nouvelle demande d'assistance (#109) : sujet, message
// et rapport facultatif (prérempli depuis « Signaler un problème » sur la page des rapports).
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using sleeptracker.DTOs.Support;
using sleeptracker.Enums;
using sleeptracker.Services.Support;

namespace sleeptracker.Areas.Identity.Pages.Account.Manage;

public class SupportNewModel(ISupportService support) : PageModel
{
    [BindProperty]
    public NewInput Input { get; set; } = new();

    public IReadOnlyList<SupportReportDto> Reports { get; private set; } = [];

    public class NewInput
    {
        public SupportTopic? Topic { get; set; }
        public string? Body { get; set; }
        public int? ReportId { get; set; }
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task OnGetAsync(int? reportId, CancellationToken ct)
    {
        Reports = await support.GetReportOptionsAsync(UserId, ct);
        // Depuis un rapport : sujet « Rapports » et rapport joint, seulement s'il appartient à l'utilisateur
        if (reportId is { } id && Reports.Any(r => r.Id == id))
        {
            Input.ReportId = id;
            Input.Topic = SupportTopic.Reports;
        }
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        // Valeurs illisibles (sujet inconnu) : même message que le champ vide
        ModelState.Clear();
        var (result, id) = await support.CreateAsync(UserId, Input.Topic, Input.Body, Input.ReportId, ct);
        if (result.Status == SupportResult.Saved) return RedirectToPage("./SupportRequest", new { id, created = true });
        foreach (var error in result.Errors) ModelState.AddModelError($"Input.{error.Field}", error.MessageKey);
        Reports = await support.GetReportOptionsAsync(UserId, ct);
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return Page();
    }
}
