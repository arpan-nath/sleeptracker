# Web API (`/api`)

L'app expose sous `/api` les nuits, les habitudes, les crédits et le tableau de bord de l'utilisateur connecté, pour le client React. Les contrôleurs (`Controllers/Api/`) ne contiennent aucun calcul : ils appellent les mêmes services que les pages Razor (`ISleepTrackingService`, `IHabitService`, `ICreditService`, `IDashboardService`) et traduisent leurs résultats en codes HTTP.

## Documentation interactive (Swagger)

En développement (`dotnet run --project sleeptracker`) :

| Quoi | Adresse |
|---|---|
| Swagger UI | <http://localhost:5175/swagger> |
| Document OpenAPI | <http://localhost:5175/openapi/v1.json> |

Swagger n’est exposé qu’en développement (et dans les tests d’intégration). Il décrit chaque endpoint, ses paramètres, ses corps JSON et ses codes d'erreur.

## Authentification

Le catalogue de matériel est une exception publique en lecture seule : les visiteurs peuvent appeler GET /api/equipment comme la page Matériel.

`/api` n'accepte que les **jetons d'accès** (JWT) émis par Duende IdentityServer avec la portée `sleeptrack.api`, obtenus par le client React par authorization code + PKCE (voir [authentification.md](authentification.md)). Le cookie de session des pages Razor ne suffit pas.

- Sans jeton, ou avec un jeton invalide ou expiré : **401** en ProblemDetails.
- Avec un jeton sans la portée `sleeptrack.api` (par exemple celui du client MCP) : **403**.
- L'utilisateur est toujours celui du jeton (`sub`) : aucun endpoint n'accepte un identifiant d'utilisateur. Une nuit ou une journée d'un autre utilisateur répond **404**, comme une entrée inexistante.
- Les écritures n'acceptent que `application/json` (sinon **415**).

Pour essayer l'API dans Swagger, il faut un jeton : le plus simple est de passer par le client React (voir [frontend-react/README.md](../frontend-react/README.md)).

## Endpoints

| Méthode et route | Rôle | Succès |
|---|---|---|
| GET /api/equipment?categoryIds=1&categoryIds=2&lang=fr | Catalogue public affilié, filtrable par plusieurs catégories ; la réponse ne contient pas l’URL marchande. | 200 |
| `GET /api/dashboard?period=7` | Tableau de bord sur 7, 30 ou 90 jours (toute autre valeur devient 7 ; `period` de la réponse donne la période utilisée). | 200 |
| `GET /api/credits` | Solde, forfaits disponibles, historique et lien de parrainage de l'utilisateur connecté. | 200 |
| `POST /api/credits/checkout` | Crée une session Checkout Stripe pour un forfait disponible ; le corps JSON contient `packageId`. Les crédits restent attribués par le webhook Stripe confirmé. | 200, 404 ou 503 |
| `GET /api/sleep-entries` | Nuits, de la plus récente à la plus ancienne. | 200 |
| `GET /api/sleep-entries/{id}` | Une nuit. | 200 |
| `POST /api/sleep-entries` | Enregistre une nuit (une par date de réveil). | 201 + `Location` |
| `PUT /api/sleep-entries/{id}` | Modifie une nuit. | 200 |
| `DELETE /api/sleep-entries/{id}` | Supprime une nuit. | 204 |
| `GET /api/sleep-entries/duration?bedtime=23:00&wakeTime=07:00&sleepOnsetMinutes=15&awakenings=1` | Aperçu de la durée réelle et de l'écart à l'objectif, sans rien enregistrer. | 200 |
| `GET /api/habit-entries` | Journées d'habitudes. | 200 |
| `GET /api/habit-entries/{id}` | Une journée. | 200 |
| `POST /api/habit-entries` | Enregistre une journée (une par date). | 201 + `Location` |
| `PUT /api/habit-entries/{id}` | Modifie une journée. | 200 |
| `DELETE /api/habit-entries/{id}` | Supprime une journée. | 204 |

Les dates sont au format `AAAA-MM-JJ` et les heures `HH:mm:ss`. Les noms de champs JSON sont en camelCase (`sleepOnsetMinutes`). Après un enregistrement, le score est recalculé et poussé par SignalR comme depuis les pages Razor.

Exemple de corps pour une nuit :

```json
{
  "date": "2026-11-26",
  "bedtime": "23:00:00",
  "wakeTime": "07:00:00",
  "sleepOnsetMinutes": 15,
  "awakenings": 1,
  "qualityRating": 7,
  "refreshmentRating": 6,
  "notes": "Réveil avant l'alarme"
}
```

Exemple de corps pour créer une session de paiement :

```json
{ "packageId": 1 }
```

## Erreurs

Toutes les erreurs sont au format ProblemDetails (RFC 9457, `application/problem+json`). Les messages sont localisés selon la culture de la requête (cookie de langue de l'app, sinon `Accept-Language`) : français par défaut, anglais ou espagnol.

| Code | Quand | Contenu utile |
|---|---|---|
| 400 | JSON illisible, valeur non convertible (ex. `"date": "demain"`) ou champ obligatoire absent. | `errors` : messages par champ. |
| 401 | Pas de jeton, ou jeton invalide ou expiré. | — |
| 403 | Jeton sans la portée `sleeptrack.api`. | — |
| 404 | Entrée inexistante, appartenant à un autre utilisateur, ou forfait de crédits indisponible. | `title` |
| 409 | Une autre entrée existe déjà pour cette date. | `title` |
| 415 | Corps qui n'est pas du JSON. | — |
| 422 | Requête bien formée, mais refusée par les règles métier (date future, valeur hors bornes, durée de sommeil impossible). | `errors` : messages localisés par champ ; `codes` : codes stables par champ. |
| 503 | Le paiement ne peut pas être ouvert en raison d'une configuration ou d'une indisponibilité de Stripe. | `title` |

Exemple de 422 :

```json
{
  "type": "https://tools.ietf.org/html/rfc4918#section-11.2",
  "title": "La nuit n’a pas été enregistrée. Vérifiez les champs signalés ci-dessous.",
  "status": 422,
  "errors": { "date": ["La date ne peut pas être dans le futur."] },
  "codes": { "date": ["future_date"] },
  "traceId": "00-…"
}
```

Le client doit baser sa logique sur `codes` (`future_date`, `out_of_range`, `too_long`, `invalid_duration`), jamais sur le texte des messages. Une erreur globale a un nom de champ vide (`""`).

## Tests

`sleeptracker.Tests/Api/` démarre l'app complète (`WebApplicationFactory<Program>`) sur une base SQLite en mémoire, dans l'environnement `Testing`. Avec l'en-tête `X-Test-User`, une requête `/api` est authentifiée pour cet utilisateur ; sans lui, c'est la vraie validation des jetons qui répond. Les jetons réels (PKCE, client MCP) sont testés dans `AuthTests`. Ces tests couvrent les codes 201, 204, 400, 401, 404, 409, 415 et 422, la localisation des messages, l'isolation entre utilisateurs et le contenu du document OpenAPI.

```bash
dotnet test backend-dotnet/sleeptracker/sleeptracker.slnx --filter "FullyQualifiedName~Tests.Api"
```
