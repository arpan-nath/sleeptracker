// Services/Identity/IdentityServerConfig.cs — Duende IdentityServer (issue #45) : ressources, portées et clients.
// Les pages Razor gardent le cookie Identity ; /api et le hub acceptent un jeton d'accès (JWT) émis par ce serveur.
//   - sleeptrack-react : client React, authorization code + PKCE, sans secret ; jeton gardé en mémoire par le client.
//   - sleeptrack-mcp   : futur serveur MCP, client credentials, portée « sleeptrack.mcp » seulement (droits limités).
// Configuration : section "IdentityServer" (voir documentation/authentification.md). Aucun secret dans le dépôt.
using Duende.IdentityServer;
using Duende.IdentityServer.Models;

namespace sleeptracker.Services.Identity;

public static class ApiAuth
{
    /// <summary>Schéma des requêtes /api : renvoie vers la validation locale des jetons (LocalApi de Duende).</summary>
    public const string Scheme = "SleepTrackApi";

    /// <summary>Utilisateur connecté avec un jeton portant la portée <see cref="ApiScope"/>.</summary>
    public const string UserPolicy = "ApiUser";

    /// <summary>Tout compte actif avec un jeton du client React, usager ou administrateur (ex. /api/account/access).</summary>
    public const string AccountPolicy = "ApiAccount";

    /// <summary>
    /// Administration depuis le client React (issue #86) : un rôle administratif relu en base (le jeton ne porte pas les
    /// rôles). Chaque contrôleur ajoute la politique de sa section, avec les mêmes rôles que les pages Razor.
    /// </summary>
    public const string AdminPolicy = "ApiAdmin";
    public const string AdminUsersPolicy = "ApiAdminUsers";
    public const string AdminArticlesPolicy = "ApiAdminArticles";
    public const string AdminEquipmentPolicy = "ApiAdminEquipment";
    public const string AdminAuditPolicy = "ApiAdminAudit";
    public const string WriterReviewPolicy = "ApiWriterReview";
    public const string SupportPolicy = "ApiSupport";

    /// <summary>Client MCP (client credentials) avec la portée <see cref="McpScope"/>.</summary>
    public const string McpPolicy = "McpClient";

    /// <summary>Hub des scores : cookie des pages Razor, ou jeton utilisateur du client React.</summary>
    public const string HubPolicy = "ScoreHub";

    /// <summary>Hub du support (#109) : cookie de l'administration Razor ou jeton du client React, rôles du support.</summary>
    public const string SupportHubPolicy = "SupportHub";

    public const string ApiScope = "sleeptrack.api";
    public const string McpScope = "sleeptrack.mcp";
    public const string ApiResourceName = "sleeptrack";

    public const string ReactClientId = "sleeptrack-react";
    public const string McpClientId = "sleeptrack-mcp";
    /// <summary>App mobile React Native / Expo (#108) : client public, code + PKCE, retour par schéma d'URL.</summary>
    public const string MobileClientId = "sleeptrack-mobile";
    public const string MobileRedirectUri = "sleeptrack://callback";

    /// <summary>Chemin du client React, sous lequel il reçoit le code d'autorisation (/app/callback).</summary>
    public const string ReactBasePath = "/app/";
}

/// <summary>Section "IdentityServer" de la configuration (variables d'environnement IdentityServer__…).</summary>
public sealed class IdentityServerSettings
{
    public const string SectionName = "IdentityServer";

    /// <summary>Origines qui servent le client React (ex. https://sleeptrack.exemple.com). Développement : Vite.</summary>
    public string[] ReactOrigins { get; set; } = ["http://localhost:5173", "http://127.0.0.1:5173"];

    /// <summary>
    /// Adresses de retour supplémentaires de l'app mobile (#108), en plus de « sleeptrack://callback » (build de l'app). Avec
    /// Expo Go en développement : l'adresse exp://…/--/callback affichée par Metro (IdentityServer:MobileRedirectUris:0, user-secrets).
    /// </summary>
    public string[] MobileRedirectUris { get; set; } = [];

    /// <summary>Origines valides de <see cref="ReactOrigins"/> (http(s), sans chemin, identifiants ni paramètres), sans « / » final.</summary>
    public string[] ValidReactOrigins() => ReactOrigins
        .Select(value => Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ? uri : null)
        .Where(uri => uri is not null
                      && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                      && string.IsNullOrEmpty(uri.UserInfo)
                      && uri.AbsolutePath == "/"
                      && uri.Query.Length == 0
                      && uri.Fragment.Length == 0)
        .Select(uri => uri!.GetLeftPart(UriPartial.Authority))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    /// <summary>Origine de la requête (en-tête Origin) si elle figure dans <see cref="ReactOrigins"/> ; sinon null.</summary>
    public string? MatchReactOrigin(string? requestOrigin) =>
        Uri.TryCreate(requestOrigin, UriKind.Absolute, out var origin)
            ? ValidReactOrigins().FirstOrDefault(value =>
                string.Equals(value, origin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
            : null;

    /// <summary>Secret du client MCP. Vide : le client MCP n'existe pas (aucun jeton ne peut être demandé pour lui).</summary>
    public string? McpClientSecret { get; set; }

    /// <summary>Dossier des clés de signature des jetons (doit persister). Vide : « keys » dans le dossier de l'app.</summary>
    public string? KeyPath { get; set; }
}

public static class IdentityServerConfig
{
    public static IEnumerable<IdentityResource> IdentityResources =>
    [
        new IdentityResources.OpenId(),
        new IdentityResources.Profile()
    ];

    public static IEnumerable<ApiScope> ApiScopes =>
    [
        new(ApiAuth.ApiScope, "Données de l'utilisateur connecté (SleepTrack)"),
        new(ApiAuth.McpScope, "Outils MCP de SleepTrack (droits limités)")
    ];

    // Ressource « sleeptrack » : les jetons portent l'audience correspondante
    public static IEnumerable<ApiResource> ApiResources =>
    [
        new(ApiAuth.ApiResourceName, "API SleepTrack") { Scopes = { ApiAuth.ApiScope, ApiAuth.McpScope } }
    ];

    public static IEnumerable<Client> Clients(IdentityServerSettings settings)
    {
        var origins = settings.ReactOrigins.Select(o => o.TrimEnd('/')).ToArray();
        yield return new Client
        {
            ClientId = ApiAuth.ReactClientId,
            ClientName = "SleepTrack (React)",
            AllowedGrantTypes = GrantTypes.Code,
            RequirePkce = true,
            RequireClientSecret = false,
            RequireConsent = false,
            RedirectUris = origins.Select(o => $"{o}{ApiAuth.ReactBasePath}callback").ToList(),
            // Garder /app/ pour les onglets ouverts avant la mise à jour ; les nouveaux retours visent l’accueil public.
            PostLogoutRedirectUris = origins.SelectMany(o => new[] { $"{o}{ApiAuth.ReactBasePath}", $"{o}{ApiAuth.ReactBasePath}home" }).ToList(),
            AllowedCorsOrigins = origins,
            AllowedScopes =
            {
                IdentityServerConstants.StandardScopes.OpenId,
                IdentityServerConstants.StandardScopes.Profile,
                ApiAuth.ApiScope
            },
            // Pas de jeton de rafraîchissement : le jeton reste en mémoire et la session de l'app le renouvelle
            AllowOfflineAccess = false,
            AccessTokenLifetime = 3600
        };

        // App mobile (#108) : même page de connexion et mêmes API que le client React. Le navigateur système ouvre la
        // connexion, puis revient dans l'app par son schéma d'URL. Jeton de rafraîchissement à usage unique, gardé dans
        // le stockage sécurisé du téléphone, pour ne pas redemander le mot de passe toutes les heures.
        var mobileRedirects = settings.MobileRedirectUris.Prepend(ApiAuth.MobileRedirectUri)
            .Select(u => u.Trim()).Where(u => u.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        yield return new Client
        {
            ClientId = ApiAuth.MobileClientId,
            ClientName = "SleepTrack (mobile)",
            AllowedGrantTypes = GrantTypes.Code,
            RequirePkce = true,
            RequireClientSecret = false,
            RequireConsent = false,
            RedirectUris = mobileRedirects,
            PostLogoutRedirectUris = mobileRedirects,
            AllowedScopes =
            {
                IdentityServerConstants.StandardScopes.OpenId,
                IdentityServerConstants.StandardScopes.Profile,
                ApiAuth.ApiScope
            },
            AllowOfflineAccess = true,
            RefreshTokenUsage = TokenUsage.OneTimeOnly,
            RefreshTokenExpiration = TokenExpiration.Sliding,
            SlidingRefreshTokenLifetime = 14 * 24 * 3600,
            AbsoluteRefreshTokenLifetime = 30 * 24 * 3600,
            AccessTokenLifetime = 3600
        };

        if (!string.IsNullOrWhiteSpace(settings.McpClientSecret))
        {
            yield return new Client
            {
                ClientId = ApiAuth.McpClientId,
                ClientName = "SleepTrack MCP",
                AllowedGrantTypes = GrantTypes.ClientCredentials,
                ClientSecrets = { new Secret(settings.McpClientSecret.Sha256()) },
                AllowedScopes = { ApiAuth.McpScope },
                AccessTokenLifetime = 900
            };
        }
    }
}
