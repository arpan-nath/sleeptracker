// Services/Identity/ExpoGoRedirectUriValidator.cs — développement seulement (#108) : Expo Go renvoie la connexion de
// l'app mobile vers exp://<adresse du poste>:<port>/--/callback, adresse qui change d'un PC et d'un réseau à l'autre
// (démonstration sur un autre poste). En plus des adresses enregistrées, on accepte donc ce seul format, pour le seul
// client mobile. Jamais enregistré hors développement : la production n'accepte que sleeptrack://callback.
using System.Text.RegularExpressions;
using Duende.IdentityServer.Configuration;
using Duende.IdentityServer.Models;
using Duende.IdentityServer.Validation;

namespace sleeptracker.Services.Identity;

public sealed partial class ExpoGoRedirectUriValidator(IdentityServerOptions options) : StrictRedirectUriValidator(options)
{
    public static bool IsExpoGoCallback(Client client, string uri) =>
        client.ClientId == ApiAuth.MobileClientId && IsExpoGoUri(uri);

    public static bool IsExpoGoUri(string uri) => ExpoGoCallback().IsMatch(uri);

    public override async Task<bool> IsRedirectUriValidAsync(RedirectUriValidationContext context, CancellationToken ct) =>
        await base.IsRedirectUriValidAsync(context, ct) || IsExpoGoCallback(context.Client, context.RequestedUri);

    public override async Task<bool> IsPostLogoutRedirectUriValidAsync(string requestedUri, Client client, CancellationToken ct) =>
        await base.IsPostLogoutRedirectUriValidAsync(requestedUri, client, ct) || IsExpoGoCallback(client, requestedUri);

    // exp://192.168.2.133:8081/--/callback, exp://localhost:8081/--/callback, exp://10.0.2.2:8081/--/callback
    [GeneratedRegex(@"^exp://(localhost|\d{1,3}(\.\d{1,3}){3}|[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)*):\d{2,5}/--/callback$")]
    private static partial Regex ExpoGoCallback();
}
