// Controllers/Api/Admin/AdminOverviewApiController.cs — accueil de l'administration React (issue #86) : mêmes compteurs,
// raccourcis, statistiques par période et audit récent que Views/Admin/Index.cshtml, par IAdminOverviewService et
// AdminStatisticsService (droits relus en base pour chaque compteur et chaque série).
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Admin;
using sleeptracker.DTOs.Common;
using sleeptracker.Services;

namespace sleeptracker.Controllers.Api.Admin;

[Route("api/admin")]
public sealed class AdminOverviewApiController(IAdminOverviewService overview, AdminStatisticsService statistics,
    IStringLocalizer<SharedResource> localizer) : AdminApiControllerBase(localizer)
{
    private const string InvalidTitle = "Check the highlighted fields before continuing.";

    public sealed record OverviewResponse(long? Registrations, long? GeneratedReports, long? SoldCredits,
        AdminOverviewQueuesDto? Queues, bool CanViewAudit, IReadOnlyList<AdminAuditEntryView> RecentAudit, bool HasManualTestData);

    [HttpGet("overview")]
    public async Task<ActionResult<OverviewResponse>> Overview(CancellationToken ct)
    {
        try
        {
            var model = await overview.GetAsync(UserId, ct);
            return new OverviewResponse(model.Registrations, model.GeneratedReports, model.SoldCredits, model.Queues, model.CanViewAudit,
                (model.RecentAudit ?? []).Select(e => AdminAuditEntryView.From(e, Localizer)).ToList(), model.HasManualTestData);
        }
        catch (UnauthorizedAccessException) { return ForbiddenProblem(); }
    }

    /// <summary>
    /// Statistiques par période, mêmes règles que le formulaire de Views/Admin/_Statistics.cshtml. Sans dates : la période
    /// par défaut du service. Erreurs : 422 avec le champ (from, to, period, comparisonMode, referenceFrom, referenceTo).
    /// </summary>
    [HttpGet("statistics")]
    public async Task<ActionResult<AdminStatisticsDto>> Statistics(DateOnly? from, DateOnly? to, CancellationToken ct,
        StatisticsPeriod period = StatisticsPeriod.Day, StatisticsComparisonMode comparisonMode = StatisticsComparisonMode.Previous,
        DateOnly? referenceFrom = null, DateOnly? referenceTo = null)
    {
        var errors = new List<FieldError>();
        if (!Enum.IsDefined(period)) errors.Add(new("period", "invalid", "Choose a valid grouping."));
        if (!Enum.IsDefined(comparisonMode)) errors.Add(new("comparisonMode", "invalid", "Choose a valid comparison mode."));
        if (comparisonMode == StatisticsComparisonMode.Custom)
        {
            if (referenceFrom is null) errors.Add(new("referenceFrom", "required", "Choose the reference period start date."));
            if (referenceTo is null) errors.Add(new("referenceTo", "required", "Choose the reference period end date."));
        }
        if (errors.Count > 0) return UnprocessableProblem(InvalidTitle, errors);

        try { return await statistics.GetAsync(UserId, from, to, period, ct, comparisonMode, referenceFrom, referenceTo); }
        catch (UnauthorizedAccessException) { return ForbiddenProblem(); }
        // Dates hors limites (fin future, plage trop longue…) : le service donne le champ et la clé du message
        catch (ArgumentException e) { return UnprocessableProblem(InvalidTitle, [new(e.ParamName ?? "", "invalid", e.Message.Split(" (Parameter")[0])]); }
    }
}
