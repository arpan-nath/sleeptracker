using Microsoft.Extensions.FileProviders;
using Microsoft.Net.Http.Headers;

namespace sleeptracker.Services.Navigation;

/// <summary>
/// Sert le build du client React (frontend-react/dist) sous /app en production (issue #86) : fichiers du build, puis
/// index.html pour toute autre adresse /app/... (liens directs et rafraîchissement ; le routeur React choisit l'écran).
/// Activé seulement si ReactClient:RootPath désigne un dossier avec index.html (l'image Docker le fournit). En
/// développement, Vite sert /app sur son propre port.
/// </summary>
public static class ReactClientHosting
{
    public const string SettingName = "ReactClient:RootPath";
    public const string BasePath = "/app";

    /// <summary>Dossier du build, ou null si le client React n'est pas servi par cette instance.</summary>
    public static string? RootPath(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration[SettingName];
        if (string.IsNullOrWhiteSpace(configured)) return null;
        var root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, configured));
        return File.Exists(Path.Combine(root, "index.html")) ? root : null;
    }

    /// <summary>Fichiers du build (JS, CSS, images), avant l'authentification : ils sont publics et immuables.</summary>
    public static void UseReactClientFiles(this WebApplication app, string root) =>
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(root),
            RequestPath = BasePath,
            // Noms avec empreinte sous /app/assets : cache long ; le reste (index.html…) est revalidé
            OnPrepareResponse = ctx => ctx.Context.Response.Headers[HeaderNames.CacheControl] =
                ctx.Context.Request.Path.StartsWithSegments(BasePath + "/assets") ? "public, max-age=31536000, immutable" : "no-cache",
        });

    /// <summary>Toute autre adresse /app/... reçoit index.html.</summary>
    public static void MapReactClientFallback(this WebApplication app, string root)
    {
        var index = Path.Combine(root, "index.html");
        app.MapGet(BasePath + "/{**path}", async context =>
        {
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers[HeaderNames.CacheControl] = "no-cache";
            await context.Response.SendFileAsync(index, context.RequestAborted);
        }).AllowAnonymous();
    }
}
