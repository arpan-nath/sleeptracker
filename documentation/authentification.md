# Authentification : cookie, IdentityServer et jetons d'accès

SleepTrack utilise deux mécanismes, selon le client (issue #45) :

| Client | Mécanisme | Où |
|---|---|---|
| Pages Razor | Cookie de session ASP.NET Core Identity, comme avant | toute l'app sauf `/api` |
| Client React (`frontend-react/`) | Jeton d'accès (JWT) obtenu par **authorization code + PKCE**, gardé en mémoire | `/api`, hub `/hubs/score` |
| Futur serveur MCP (issue #46) | Jeton d'accès obtenu par **client credentials**, portée limitée | ses propres endpoints (à créer) |

Les jetons sont émis par **Duende IdentityServer**, hébergé dans l'app elle-même (`/connect/authorize`, `/connect/token`, `/.well-known/openid-configuration`). La connexion de l'utilisateur reste la page Identity `/Identity/Account/Login`. Il n'y a pas de second formulaire : IdentityServer y renvoie l'utilisateur, puis reprend la main.

## Règles

- **`/api` n'accepte que les jetons d'accès** portant la portée `sleeptrack.api`. Une requête avec le seul cookie de session reçoit **401**. Un jeton sans cette portée (par exemple celui du client MCP) reçoit **403**. Les réponses suivent le format ProblemDetails (voir [api.md](api.md)).
- **Le hub `/hubs/score`** accepte le cookie (pages Razor) ou un jeton utilisateur. Le client JavaScript de SignalR envoie le jeton dans `?access_token=`, que `Hubs/HubAccessToken.cs` recopie dans l'en-tête `Authorization` pour ce chemin seulement.
- **L'utilisateur d'une requête vient toujours de la session ou du jeton** (`sub`), jamais d'une valeur envoyée par le client.
- Les jetons sont validés **localement** (`AddLocalApi` de Duende) : l'API vit dans la même app que IdentityServer, il n'y a donc aucun appel réseau vers soi-même, et le fonctionnement est le même derrière le proxy Vite, dans les tests et en conteneur.

## Clients et portées

| Élément | Valeur |
|---|---|
| Ressource d'API | `sleeptrack` (audience des jetons) |
| Portée utilisateur | `sleeptrack.api` : données de l'utilisateur connecté |
| Portée MCP | `sleeptrack.mcp` : outils MCP, droits limités |
| Client React | `sleeptrack-react` : public (sans secret), PKCE obligatoire, retour sur `<origine>/app/callback`, jeton valable 1 h, pas de jeton de rafraîchissement |
| Client MCP | `sleeptrack-mcp` : client credentials, portée `sleeptrack.mcp` seulement, jeton valable 15 min. Il n'existe que si son secret est configuré. |

La définition est dans `Services/Identity/IdentityServerConfig.cs`, et les politiques d'autorisation (`ApiUser`, `McpClient`, `ScoreHub`) dans `Program.cs`. Un futur endpoint MCP se protège avec `[Authorize(Policy = ApiAuth.McpPolicy)]`. Les outils MCP à exposer restent à décider (issue #51).

## Client React

`frontend-react/src/auth/auth.ts` (bibliothèque `oidc-client-ts`) :

1. Au chargement de `/app/`, sans jeton en mémoire, le client part vers `/connect/authorize` avec un défi PKCE.
2. Sans session, IdentityServer affiche la page de connexion de l'app. Avec une session (cookie), il renvoie aussitôt un code : un rechargement de page ne redemande donc pas le mot de passe.
3. De retour sur `/app/callback`, le client échange le code contre le jeton (`/connect/token`), le garde **en mémoire seulement**, puis revient à la page demandée.
4. `apiFetch` ajoute `Authorization: Bearer <jeton>`. Un 401 relance la connexion.

## Configuration

Section `IdentityServer`, par user-secrets en local ou variables d'environnement en déploiement :

| Variable | Défaut | Rôle |
|---|---|---|
| `IdentityServer__ReactOrigins__0`, `__1`… | `http://localhost:5173`, `http://127.0.0.1:5173` | Origines qui servent le client React. Les adresses de retour en découlent (`<origine>/app/callback`). |
| `IdentityServer__McpClientSecret` | *(vide)* | Secret du client MCP. Vide : client MCP désactivé. |
| `IdentityServer__KeyPath` | `keys/` dans le dossier de l'app ; `/home/app/keys/identityserver` dans l'image Docker | Clés de signature des jetons, créées et renouvelées automatiquement. Le dossier doit persister (volume), sinon les jetons en cours deviennent invalides au redémarrage. Il est ignoré par git. |
| `Duende__IdentityServer__LicenseKey` | *(vide)* | Licence Duende. Sans elle, Duende fonctionne mais journalise une erreur de licence : c'est permis en développement et en test, mais une licence est exigée en production. L'édition Community, gratuite sous certaines conditions de revenus, est à demander à Duende. |

Exemple pour le serveur MCP en local :

```bash
dotnet user-secrets set 'IdentityServer:McpClientSecret' 'un-secret-long-et-aleatoire' --project sleeptracker
```

```bash
curl -s -X POST http://localhost:5175/connect/token \
  -d grant_type=client_credentials -d client_id=sleeptrack-mcp \
  -d client_secret=un-secret-long-et-aleatoire -d scope=sleeptrack.mcp
```

## Tests

`sleeptracker.Tests/Api/AuthTests.cs` couvre :
- le document de découverte ;
- le vrai parcours authorization code + PKCE (connexion par la page Identity, code, échange contre le jeton) et l'accès à `/api` avec ce jeton ;
- le 403 d'un jeton sans la portée `sleeptrack.api` et le 401 d'un jeton invalide ;
- le client MCP : jeton obtenu, endpoints utilisateurs refusés (403), portée utilisateur refusée, mauvais secret refusé ;
- le 401 de `/api` avec le seul cookie, alors que `/Dashboard` fonctionne avec ce même cookie ;
- l'accès au hub avec `?access_token=`.

## Points d'attention

- Avec Duende, la session Identity porte les claims OpenID Connect (`sub`, `name`, `role`). `NameIdentifierClaimsFactory` y garde aussi `ClaimTypes.NameIdentifier`, que lisent les contrôleurs Razor : un contrôleur peut continuer à l'utiliser.
- Duende passe le cookie de session en `SameSite=None`, que les navigateurs refusent sans HTTPS. `Program.cs` le remet à `Lax` : la surveillance de session par iframe n'est pas utilisée.
- Les autorisations, les codes et les consentements sont gardés en mémoire (magasin par défaut de Duende) : un redémarrage interrompt seulement les connexions en cours. Une base pour ce magasin ne serait utile qu'avec plusieurs instances de l'app.
