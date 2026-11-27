// Controllers/Api/ApiControllerBase.cs — base des contrôleurs de /api : jeton d'accès obligatoire, réponses JSON,
// utilisateur tiré de l'identité connectée, erreurs au format ProblemDetails (RFC 9457) avec messages localisés.
// Aucun calcul ici : tout passe par les services, comme pour les contrôleurs MVC.
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Common;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api;

[ApiController]
// Jeton d'accès avec la portée « sleeptrack.api » (client React) ; le cookie des pages Razor ne suffit pas
[Authorize(Policy = ApiAuth.UserPolicy)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public abstract class ApiControllerBase(IStringLocalizer<SharedResource> localizer) : ControllerBase
{
    protected IStringLocalizer<SharedResource> Localizer => localizer;

    /// <summary>Identifiant de l'utilisateur connecté, jamais une valeur fournie par le client.</summary>
    protected string UserId => (User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")) is { Length: > 0 } id
        ? id
        : throw new InvalidOperationException(
            "Utilisateur connecté sans identifiant (claim NameIdentifier absent) : requête API refusée.");

    /// <summary>404 avec un message localisé.</summary>
    protected ObjectResult NotFoundProblem(string messageKey) =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: localizer[messageKey]);

    /// <summary>409 : une autre entrée existe déjà pour cette date.</summary>
    protected ObjectResult ConflictProblem(string messageKey) =>
        Problem(statusCode: StatusCodes.Status409Conflict, title: localizer[messageKey]);

    /// <summary>
    /// 422 : la requête est bien formée mais refusée par les règles métier. <c>errors</c> donne les messages localisés
    /// par champ (nom JSON) ; <c>codes</c> donne les codes stables (ex. « future_date ») à utiliser dans la logique du client.
    /// Une erreur globale a un nom de champ vide.
    /// </summary>
    protected ObjectResult UnprocessableProblem(string titleKey, IReadOnlyList<FieldError> errors)
    {
        // Fabrique de MVC : mêmes « type » et « traceId » que les autres erreurs
        var problem = ProblemDetailsFactory.CreateValidationProblemDetails(
            HttpContext, new ModelStateDictionary(), StatusCodes.Status422UnprocessableEntity, localizer[titleKey]);
        foreach (var group in errors.GroupBy(e => JsonName(e.Field)))
            problem.Errors[group.Key] = group.Select(e => localizer[e.MessageKey].Value).ToArray();
        problem.Extensions["codes"] = errors
            .GroupBy(e => JsonName(e.Field))
            .ToDictionary(g => g.Key, g => g.Select(e => e.Code).ToArray());

        return new ObjectResult(problem) { StatusCode = StatusCodes.Status422UnprocessableEntity };
    }

    private static string JsonName(string field) => JsonNamingPolicy.CamelCase.ConvertName(field);
}
