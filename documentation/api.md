# Web API (`/api`)

Les interfaces Razor et React coexistent : `/Credits`, `/Reports`, `/Equipment`, `/Identity/Account/Manage` et `/WriterApplications` affichent leurs pages Razor, tandis que les routes `/app/...` et les API existantes sont conservées. Un profil incomplet renvoie les pages MVC vers `/Identity/Account/Manage` ; la réponse API conserve `/app/profile`. Les deux interfaces utilisent les mêmes services et la même base. Les tests des parcours Razor restaurés sont séparés des scénarios API de la branche 86. La séparation complète des autres liens React reste à réaliser.

L'app expose sous `/api` les nuits, les habitudes, les rapports, les crédits, le tableau de bord, le profil et la candidature de l'utilisateur connecté, pour le client React. Les contrôleurs (`Controllers/Api/`) ne contiennent aucun calcul : ils appellent les mêmes services que les pages Razor et traduisent leurs résultats en codes HTTP.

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
- Les écritures acceptent `application/json` ; l'envoi de candidature utilise `multipart/form-data` pour joindre le CV PDF.

Pour essayer l'API dans Swagger, il faut un jeton : le plus simple est de passer par le client React (voir [frontend-react/README.md](../frontend-react/README.md)).

## Endpoints

| Méthode et route | Rôle | Succès |
|---|---|---|
| GET /api/equipment?categoryIds=1&categoryIds=2&lang=fr | Catalogue public affilié, filtrable par plusieurs catégories ; la réponse ne contient pas l’URL marchande. | 200 |
| `GET /api/dashboard?period=7` | Tableau de bord sur 7, 30 ou 90 jours (toute autre valeur devient 7 ; `period` de la réponse donne la période utilisée). | 200 |
| `GET /api/credits` | Solde, forfaits disponibles, historique et lien de parrainage de l'utilisateur connecté. | 200 |
| `POST /api/credits/checkout` | Crée une session Checkout Stripe pour un forfait disponible ; le corps JSON contient `packageId`. Les crédits restent attribués par le webhook Stripe confirmé. | 200, 404 ou 503 |
| `GET /api/account/profile` | Profil du compte connecté et listes des fuseaux horaires et objectifs de sommeil autorisés. | 200, 404 |
| `PUT /api/account/profile` | Met à jour les champs du profil ; le corps contient `dateOfBirth`, `timezone`, `targetSleepHours`, `goal` et `preferredLanguage`. Applique la langue choisie au cookie de culture. | 204, 404 ou 422 |
| `GET /api/writer-applications` | Dernière candidature du compte, rôle de rédacteur et admissibilité à une nouvelle candidature. | 200 |
| `POST /api/writer-applications` | Envoie `motivation` et `cv` en `multipart/form-data`. Le serveur contrôle la taille configurée et valide la structure du PDF avant l'enregistrement. | 200, 403, 404, 409, 413 ou 422 |
| `GET /api/reports?id=12&start=2026-11-01&end=2026-11-07` | Solde, rapports de l'utilisateur, rapport sélectionné et dates proposées; `requestId` suit une génération, `status` et `weeklyStatus` affichent les retours MVC existants. | 200, 404 |
| `POST /api/reports` | Demande un rapport; le corps contient `dateRangeStart` et `dateRangeEnd`. La réponse `202` contient son `id`; le crédit est débité seulement si la génération réussit. | 202, 409, 422 ou 503 |
| `GET /api/reports/{id}/status` | Indique si le rapport demandé est prêt (`ready`). | 200, 404 |
| `GET /api/reports/{id}/pdf` | Ouvre le PDF en ligne, sans inscrire de téléchargement dans l'historique. | 200, 404 |
| `GET /api/reports/{id}/pdf/download` | Télécharge le PDF et inscrit l'action dans l'historique d'audit. | 200, 404 |
| `POST /api/reports/{id}/email` | Met l'envoi du PDF à l'adresse du compte en file. | 200, 404 |
| `POST /api/reports/weekly-summary` | Active ou désactive le résumé hebdomadaire; le corps contient `enabled`. | 200, 400 |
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
| 404 | Entrée ou rapport inexistant/appartenant à un autre utilisateur, ou forfait de crédits indisponible. | `title` |
| 409 | Une autre entrée existe déjà pour cette date, ou un rapport sur la même plage est déjà en cours. | `title` |
| 415 | Corps qui n'est pas du JSON. | — |
| 422 | Requête bien formée, mais refusée par les règles métier (date future, valeur hors bornes, durée de sommeil impossible, plage de rapport invalide, aucune nuit ou crédit insuffisant). | `errors` : messages localisés par champ ; `codes` : codes stables par champ. |
| 503 | Paiement ou génération du rapport indisponible en raison de la configuration du service. | `title` |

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
