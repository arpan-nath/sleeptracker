using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using sleeptracker.Services;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Scoring;
namespace sleeptracker.Controllers.Api;

[ApiController, AllowAnonymous, Route("api/home")]
public sealed class HomeApiController(ICreditService credits, IOptions<ScoringOptions> scoring) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var packages = await credits.GetActivePackagesAsync(ct);
        // La même nuit illustrative que l’accueil Razor : 7 h 45 au lit, 25 min, 3 réveils.
        var actual = TimeSpan.FromMinutes(465 - 25 - 3 * scoring.Value.MinutesPerAwakening);
        return Ok(new {
            FreeCredits = RegistrationRules.FreeCredits, Package = packages.FirstOrDefault(),
            scoring.Value.MinutesPerAwakening, RoutineWindowDays = scoring.Value.Routine.WindowDays,
            MaxTotalScore = SleepScoreCalculator.MaxTotalScore, MaxDurationPoints = SleepScoreCalculator.MaxDurationPoints,
            MaxQualityPoints = SleepScoreCalculator.MaxQualityPoints, MaxRoutinePoints = SleepScoreCalculator.MaxRoutinePoints,
            ExampleHours = actual.Hours, ExampleMinutes = actual.Minutes
        });
    }
}
