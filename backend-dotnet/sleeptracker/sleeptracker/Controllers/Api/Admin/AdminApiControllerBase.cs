// Controllers/Api/Admin/AdminApiControllerBase.cs — base des API d'administration du client React (issue #86) :
// jeton d'accès, compte actif et un rôle administratif relu en base. Chaque contrôleur ajoute la politique de sa section
// (mêmes rôles que les pages Razor) ; les services refont leurs propres contrôles à partir de l'identifiant du compte.
// Ces API n'appellent jamais les actions MVC : seulement les services existants.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using sleeptracker.Services.Identity;

namespace sleeptracker.Controllers.Api.Admin;

[Authorize(Policy = ApiAuth.AdminPolicy)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class AdminApiControllerBase(IStringLocalizer<SharedResource> localizer) : ApiControllerCore(localizer)
{
    /// <summary>403 sans corps : le service a refusé l'action pour ce compte (rôles relus en base).</summary>
    protected ObjectResult ForbiddenProblem() => Problem(statusCode: StatusCodes.Status403Forbidden);
}
