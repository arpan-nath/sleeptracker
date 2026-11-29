using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Models;

namespace sleeptracker.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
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