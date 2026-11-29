using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Scoring;

namespace sleeptracker.Controllers;

public class HomeController(ICreditService credits, IOptions<ScoringOptions> scoring) : Controller
{
    /// <summary>
    /// Page d'accueil « Une nuit » (variante C, issue #59). Le forfait affiché est le premier forfait actif :
    /// sans forfait, la page ne montre pas de prix.
    /// </summary>
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var packages = await credits.GetActivePackagesAsync(cancellationToken);
        return View(new HomeViewModel(User.Identity?.IsAuthenticated == true, RegistrationRules.FreeCredits,
            packages.FirstOrDefault(), scoring.Value.MinutesPerAwakening, scoring.Value.Routine.WindowDays));
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    /// <summary>
    /// Page d'une réponse d'erreur sans contenu (404, 400…) des pages de l'app, réexécutée par UseStatusCodePagesWithReExecute
    /// (issue #64). Le code d'origine est conservé ; /api garde ses réponses ProblemDetails.
    /// </summary>
    [ActionName("StatusCode")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult StatusPage()
    {
        // Code lu sur la réexécution, jamais dans la requête : un corps illisible (multipart vide) ne doit pas changer
        // la page, et un appel direct (/Home/StatusCode) ne choisit pas son code.
        var original = HttpContext.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodeReExecuteFeature>()?.OriginalStatusCode;
        var status = original is >= 400 and <= 599 ? original.Value : StatusCodes.Status404NotFound;
        Response.StatusCode = status;
        return View(new StatusCodeViewModel(status));
    }
}