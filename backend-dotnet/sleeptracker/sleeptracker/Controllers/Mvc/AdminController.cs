using System.Security.Claims;
using sleeptracker.DTOs.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Policy = AdminAccess.Policy)]
public sealed class AdminController(IAdminOverviewService overview, AdminStatisticsService statistics) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken, DateOnly? from = null, DateOnly? to = null, StatisticsPeriod period = StatisticsPeriod.Day)
    {
        AddDateError(nameof(from), from, "Enter a valid start date.");
        AddDateError(nameof(to), to, "Enter a valid end date.");
        if (ModelState.GetFieldValidationState(nameof(period)) == ModelValidationState.Invalid)
        {
            ModelState.Remove(nameof(period));
            ModelState.AddModelError(nameof(period), "Choose a valid grouping.");
        }
        if (ModelState.IsValid && statistics.ValidateSelection(from, to, period) is { } error)
            ModelState.AddModelError(error.Field, error.Message);

        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId)) return Forbid();
        var model = await overview.GetAsync(actorId, cancellationToken);
        if (ModelState.IsValid)
        {
            var results = await statistics.GetAsync(actorId, from, to, period, cancellationToken);
            return View(model with { Statistics = new(results.From, results.To, results.Period, results) });
        }

        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        StatisticsPeriod? selected = ModelState.GetFieldValidationState(nameof(period)) == ModelValidationState.Invalid ? null : period;
        return View(model with { Statistics = new(from, to, selected, null) });
    }

    private void AddDateError(string field, DateOnly? value, string message)
    {
        if (!Request.Query.ContainsKey(field) || value.HasValue) return;
        ModelState.Remove(field);
        ModelState.AddModelError(field, message);
    }
}
