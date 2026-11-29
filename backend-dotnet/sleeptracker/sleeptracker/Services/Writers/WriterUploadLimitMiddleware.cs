using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
namespace sleeptracker.Services.Writers;

/// <summary>Limite appliquée avant la lecture multipart, y compris par l'antiforgery.</summary>
public sealed class WriterUploadLimitMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IOptions<WriterApplicationOptions> options)
    {
        // MVC accepte aussi la barre oblique finale : appliquer la même limite avant le parsing.
        if(HttpMethods.IsPost(context.Request.Method) && string.Equals(
            context.Request.Path.Value?.TrimEnd('/'), "/WriterApplications", StringComparison.OrdinalIgnoreCase))
        {
            var limit=options.Value.MaxCvBytes+128*1024;
            if(context.Request.ContentLength>limit)
            {
                // Ne pas lire le fichier refusé ; revenir au formulaire avec une erreur localisée.
                context.Response.StatusCode=StatusCodes.Status303SeeOther;
                context.Response.Headers.Location=context.Request.PathBase + "/WriterApplications?uploadTooLarge=true";
                return;
            }
            var body=context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if(body is {IsReadOnly:false}) body.MaxRequestBodySize=limit;
            context.Features.Set<IFormFeature>(new FormFeature(context.Request,new FormOptions {MultipartBodyLengthLimit=limit}));
        }
        await next(context);
    }
}
