// Services/Identity/NativeAppReturn.cs — retour vers l'app mobile après la connexion (#108).
// Android : l'app ouvre la connexion dans le navigateur du téléphone, et Chrome comme Samsung Internet ignorent une
// redirection serveur vers un schéma d'app (sleeptrack://, exp://) : le téléphone restait sur une page blanche. Quand
// /connect/authorize renvoie vers l'app mobile depuis Android, on passe donc par une page « Ouvrir l'app » : le
// toucher du bouton est un geste de l'utilisateur, et le navigateur ouvre alors l'app (vérifié dans un émulateur
// Android avec Expo Go). Sur iPhone, la session de connexion d'iOS intercepte la redirection : rien ne change.
using Microsoft.Extensions.Options;

namespace sleeptracker.Services.Identity;

public static class NativeAppReturn
{
    public const string PagePath = "/Identity/Account/ReturnToApp";

    /// <summary>Adresse de retour de l'app mobile (code ou erreur en paramètres), seule cible acceptée par la page.</summary>
    public static bool IsAppCallback(string? target, IEnumerable<string> registered, bool development)
    {
        if (string.IsNullOrEmpty(target) || !Uri.TryCreate(target, UriKind.Absolute, out var uri)
            || uri.Scheme is "http" or "https" or "javascript" or "data" or "file")
            return false;
        var bare = target.Split('?', '#')[0];
        return registered.Prepend(ApiAuth.MobileRedirectUri).Any(r => string.Equals(r.Trim(), bare, StringComparison.Ordinal))
               || (development && ExpoGoRedirectUriValidator.IsExpoGoUri(bare));
    }

    /// <summary>Remplace la redirection de /connect/authorize vers l'app par la page « Ouvrir l'app ».</summary>
    public static Task Middleware(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Path.StartsWithSegments("/connect/authorize") && IsAndroid(context.Request.Headers.UserAgent.ToString()))
        {
            context.Response.OnStarting(() =>
            {
                var response = context.Response;
                var location = response.Headers.Location.ToString();
                if (response.StatusCode is StatusCodes.Status302Found or StatusCodes.Status303SeeOther
                    && IsAppCallback(location, Registered(context), context.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment()))
                    response.Headers.Location = $"{PagePath}?target={Uri.EscapeDataString(location)}";
                return Task.CompletedTask;
            });
        }
        return next(context);
    }

    /// <summary>Paquet Android qui reçoit le retour : Expo Go en développement (exp://), l'app SleepTrack sinon.</summary>
    public const string ExpoGoPackage = "host.exp.exponent";
    public const string AndroidPackage = "ca.crosemont.sleeptrack";

    /// <summary>
    /// Lien du bouton. Sur Android, un lien exp:// ou sleeptrack:// peut rester sans effet dans l'onglet de Chrome :
    /// on passe par une adresse intent:// qui nomme l'app à ouvrir, que Chrome et Samsung Internet ouvrent toujours.
    /// Ailleurs (iPhone), le lien direct, intercepté par la session de connexion.
    /// </summary>
    public static string LinkFor(string target, string? userAgent)
    {
        if (!IsAndroid(userAgent) || !Uri.TryCreate(target, UriKind.Absolute, out var uri))
            return target;
        var package = uri.Scheme == "exp" ? ExpoGoPackage : AndroidPackage;
        var rest = target[(uri.Scheme.Length + 3)..];
        return $"intent://{rest}#Intent;scheme={uri.Scheme};package={package};end";
    }

    private static bool IsAndroid(string? userAgent) =>
        userAgent is not null && userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase);

    public static IEnumerable<string> Registered(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<IdentityServerSettings>>().Value.MobileRedirectUris;
}
