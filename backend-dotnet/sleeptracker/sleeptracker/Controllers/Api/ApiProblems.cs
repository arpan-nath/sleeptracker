// Controllers/Api/ApiProblems.cs — réponses d'erreur des requêtes /api écrites hors d'un contrôleur
// (cookie d'authentification, gestionnaire d'exceptions), au même format ProblemDetails que les contrôleurs.
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace sleeptracker.Controllers.Api;

public static class ApiProblems
{
    public static bool IsApiRequest(HttpRequest request) => request.Path.StartsWithSegments("/api");

    /// <summary>Écrit un ProblemDetails vide avec ce statut (ex. 401 au lieu d'une redirection vers la connexion).</summary>
    public static Task WriteAsync(HttpContext context, int statusCode)
    {
        context.Response.StatusCode = statusCode;
        var problems = context.RequestServices.GetRequiredService<IProblemDetailsService>();
        return problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = { Status = statusCode }
        }).AsTask();
    }

    /// <summary>
    /// Réponse 400 de [ApiController] (JSON illisible, champ obligatoire absent) avec les mêmes noms de champs que le JSON
    /// et que les réponses 422 : « bedtime » plutôt que « Bedtime » ou « $.bedtime ».
    /// </summary>
    public static IActionResult InvalidModelState(ActionContext context)
    {
        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(context.HttpContext, context.ModelState);
        var errors = problem.Errors
            .GroupBy(e => JsonFieldName(e.Key))
            .ToDictionary(g => g.Key, g => g.SelectMany(e => e.Value).ToArray());
        problem.Errors.Clear();
        foreach (var (field, messages) in errors)
            problem.Errors[field] = messages;

        return new BadRequestObjectResult(problem);
    }

    private static string JsonFieldName(string key)
    {
        var name = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        return JsonNamingPolicy.CamelCase.ConvertName(name);
    }
}
