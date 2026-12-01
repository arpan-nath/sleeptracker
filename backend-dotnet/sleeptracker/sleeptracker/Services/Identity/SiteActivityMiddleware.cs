using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace sleeptracker.Services.Identity;

public sealed class SiteActivityMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, SiteActivityRecorder recorder)
    {
        await next(context);
        if (context.Response.StatusCode is < 200 or >= 300 || !HttpMethods.IsGet(context.Request.Method)) return;
        if (context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not { } action) return;
        var userId = context.User.Identity?.IsAuthenticated == true
            ? context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub")
            : null;
        var slug = action.ControllerName == "Articles" && action.ActionName == "Details"
            ? context.Request.RouteValues["slug"]?.ToString() : null;
        if (userId is not null || slug is not null)
            await recorder.RecordAsync(userId, slug, context.RequestAborted);
    }
}
