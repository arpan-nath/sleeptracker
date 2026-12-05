using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.WebUtilities;

namespace sleeptracker.Filters;

/// <summary>Transmet le contexte d'une liste sans accepter de destination arbitraire.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class AdminListContextAttribute(params string[] keys) : ActionFilterAttribute
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var controller = (Controller)context.Controller;
        var listPath = controller.Url.Action("Index")!;
        var request = context.HttpContext.Request;
        var isList = string.Equals(context.ActionDescriptor.RouteValues["action"], "Index", StringComparison.Ordinal);
        var candidate = isList ? listPath + request.QueryString : request.Query["returnUrl"].ToString();
        var returnUrl = Normalize(candidate, listPath, keys);
        controller.ViewData["AdminListReturnUrl"] = returnUrl;
        var executed = await next();
        if (executed.Result is not RedirectToActionResult redirect
            || (redirect.ControllerName is not null && redirect.ControllerName != context.ActionDescriptor.RouteValues["controller"])) return;
        if (redirect.ActionName == "Index") executed.Result = new LocalRedirectResult(returnUrl);
        else
        {
            // Les étapes intermédiaires (examen, confirmation, fiche) gardent le même contexte.
            redirect.RouteValues ??= new();
            redirect.RouteValues["returnUrl"] = returnUrl;
        }
    }

    internal static string Normalize(string? candidate, string listPath, params string[] keys)
    {
        if (string.IsNullOrEmpty(candidate) || candidate.Length > 4096) return listPath;
        var separator = candidate.IndexOf('?');
        var path = separator < 0 ? candidate : candidate[..separator];
        if (!string.Equals(path, listPath, StringComparison.Ordinal)) return listPath;
        var query = QueryHelpers.ParseQuery(separator < 0 ? "" : candidate[separator..]);
        // Reconstruire l'URL élimine les paramètres étrangers et encode les valeurs une seule fois.
        var values = keys.Where(key => query.TryGetValue(key, out var value) && value.Count == 1)
            .Select(key => new KeyValuePair<string, string?>(key, query[key].ToString()));
        return listPath + QueryString.Create(values);
    }
}
