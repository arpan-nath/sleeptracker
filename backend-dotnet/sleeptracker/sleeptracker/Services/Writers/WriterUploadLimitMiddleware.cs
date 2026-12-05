using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
namespace sleeptracker.Services.Writers;

/// <summary>Limite appliquée avant la lecture multipart, y compris par l'antiforgery.</summary>
public sealed class WriterUploadLimitMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        IOptions<WriterApplicationOptions> options,
        IStringLocalizer<SharedResource> localizer)
    {
        // MVC et React acceptent aussi la barre oblique finale ; limiter avant le parsing multipart.
        var path = context.Request.Path.Value?.TrimEnd('/');
        var isMvcUpload = string.Equals(path, "/WriterApplications", StringComparison.OrdinalIgnoreCase);
        var isApiUpload = string.Equals(path, "/api/writer-applications", StringComparison.OrdinalIgnoreCase);
        if (HttpMethods.IsPost(context.Request.Method) && (isMvcUpload || isApiUpload))
        {
            var limit = options.Value.MaxCvBytes + 128 * 1024;
            if (context.Request.ContentLength > limit)
            {
                if (isApiUpload)
                {
                    var message = localizer["The CV exceeds the allowed size."].Value;
                    context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                    context.Response.ContentType = "application/problem+json";
                    await context.Response.WriteAsJsonAsync(new
                    {
                        title = message,
                        status = StatusCodes.Status413PayloadTooLarge,
                        errors = new { cv = new[] { message } }
                    }, context.RequestAborted);
                }
                else
                {
                    // Ne pas lire le fichier refusé ; revenir au formulaire MVC pour son message localisé.
                    context.Response.StatusCode = StatusCodes.Status303SeeOther;
                    context.Response.Headers.Location = context.Request.PathBase + "/WriterApplications?uploadTooLarge=true";
                }
                return;
            }
            var body = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (body is { IsReadOnly: false }) body.MaxRequestBodySize = limit;
            context.Features.Set<IFormFeature>(new FormFeature(context.Request, new FormOptions { MultipartBodyLengthLimit = limit }));
        }
        await next(context);
    }
}
