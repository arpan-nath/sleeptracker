# Architecture

Ce guide sert à reprendre le projet : où se trouve quoi, et quelles règles respecter en ajoutant du code. Le détail des contrats de services est dans [services-et-dto.md](services-et-dto.md).

## Vue d’ensemble

```text
Navigateur ── pages Razor (cookie Identity) ───────┐
          └── client React /app/ (jeton d'accès) ──┤
                                                   ▼
          app ASP.NET Core (un seul projet, .NET 10)
          ├── Controllers/Mvc   pages Razor
          ├── Controllers/Api   /api (JSON)
          ├── Hubs/ScoreHub     /hubs/score (SignalR)
          ├── IdentityServer    /connect/*, /.well-known/* (Duende)
          └── Services/         règles métier ── EF Core ── SQL Server
                    ├── Email   MailKit ── SMTP (Mailpit en local)
                    ├── Background  file de tâches en mémoire
                    ├── Reports     rapports : chiffres, texte (IA), PDF (QuestPDF)
                    └── Account     profil, export et suppression du compte
```

**Un seul projet ASP.NET Core** (`backend-dotnet/sleeptracker/sleeptracker/`) porte les pages Razor, l’API, le hub SignalR et IdentityServer. Ils partagent les mêmes services : une règle métier n’est écrite qu’une fois, quel que soit le client.

## Dossiers du backend

| Dossier | Rôle |
|---|---|
| `Models/`, `Enums/` | Entités persistées (fidèles au modèle du cahier des charges) et types métier |
| `Data/` | `ApplicationDbContext`, configuration EF, données de référence (`HasData`), seed de développement, contexte des outils EF |
| `Migrations/` | Migrations EF Core |
| `DTOs/` | Contrats des services : commandes d’entrée, données de sortie, résultats (`SaveResult<TStatus>`, `FieldError`) |
| `Services/` | Règles métier, validation, accès aux données, calcul du score, courriel, tâches en arrière-plan, IdentityServer |
| `Controllers/Mvc/` | Pages Razor : lecture de la requête, appel d’un service, choix de la vue |
| `Controllers/Api/` | Endpoints `/api` : même rôle, en JSON et ProblemDetails |
| `Hubs/` | Hub SignalR des scores et identification de l’utilisateur SignalR |
| `ViewModels/` | Modèles de formulaires et de pages Razor (namespace `sleeptracker.Models.ViewModels`) |
| `Views/`, `Areas/Identity/` | Vues Razor ; pages Identity surchargées (connexion, inscription, déconnexion) |
| `Resources/` | Textes localisés `SharedResource.{fr,en,es}.resx` (clé = texte anglais) |
| `wwwroot/` | CSS (tokens, composants, pages), JS des pages ; aussi importés par le client React |

## Règles

Les trois premières sont vérifiées par des tests d’architecture (`sleeptracker.Tests/Architecture/`, NetArchTest) :

1. **Les contrôleurs et les ViewModels ne dépendent jamais du `DbContext`** : ils appellent un service.
2. **Le calcul du Score de Sommeil est pur** : `SleepScoreCalculator` ne dépend pas d’EF Core, et les mêmes entrées donnent toujours le même score.
3. **MailKit reste derrière `IEmailSender`** : seul `Services/Email` en dépend. De même, QuestPDF reste derrière `IReportPdfRenderer` (`Services/Reports/Pdf`).
4. **Aucun calcul dans les contrôleurs ni dans les vues** : moyennes, durées et scores viennent des services. Le client React ne calcule rien non plus.
5. **Les services valident avant d’écrire** et renvoient un statut avec des erreurs par champ (code stable et clé de localisation), jamais une exception pour une saisie invalide.
6. **L’utilisateur vient de l’identité connectée** (cookie ou jeton), jamais d’une valeur envoyée par le client. Les services filtrent chaque requête par cet identifiant.
7. **Le `CancellationToken` de la requête** est transmis aux services, puis à EF Core.
8. **Aucun texte d’interface en dur** : `IStringLocalizer<SharedResource>`, avec la clé dans les trois `.resx`.
9. **Aucun secret dans le dépôt** : user-secrets en local, variables d’environnement en déploiement.
10. **Le score n’est jamais présenté comme un diagnostic médical.**

## Flux principaux

**Enregistrer une nuit**, depuis Razor ou `/api` :
1. Le contrôleur appelle `ISleepTrackingService.SaveAsync(userId, commande)`.
2. Le service valide la commande, puis enregistre la nuit.
3. Il appelle `ISleepDataChangeHandler`, qui recalcule les scores concernés (`ISleepScoreService`) puis notifie l’utilisateur par SignalR (`ScoreUpdated`).
4. Les pages ouvertes (Razor ou React) se mettent à jour sans rechargement.
   - `score-live.js` met à jour les scores affichés (`[data-st-score][data-st-date]`) et annonce « Score mis à jour à HH:MM », sauf si la page se redessine elle-même (`preventDefault()` sur `st:score-updated`).
   - Le tableau de bord Razor (`dashboard.js`) relit alors sa page pour la période affichée et remplace tout son contenu : indicateurs, dernier score, graphiques, tableaux de données, historique et état vide restent cohérents (issue #66). Aucun calcul dans le navigateur. Le tableau de bord applique les valeurs et annonce « Score mis à jour » seulement après le remplacement réussi ; si la relecture échoue, rien n'est modifié. Le focus est retrouvé dans sa section (par adresse puis par rang, sinon un voisin de la même section). L'annonce passe par la région `role="status"` masquée de `_ScoreLive`, placée hors du bloc remplacé : elle reste accessible dans les deux états, vide ou avec nuits. Le remplacement est abandonné si la langue ou le compte connecté ont changé dans un autre onglet, et ignoré (sans annonce) si le rendu reçu est identique. Une relecture bloquée est abandonnée après 10 s, pour laisser passer la mise à jour suivante ; une erreur passagère (réseau, 408, 429, 5xx) est retentée jusqu'à trois fois (2, 5 puis 15 s). Un tableau de données ouvert et inchangé garde son nœud ; un tableau modifié est rouvert. La position de lecture est gardée : le contrôle focalisé (ou, sans focus visible, la carte en haut de l'écran, repérée par son titre ou par `data-st-anchor` pour les indicateurs ; dans un tableau ouvert, la première ligne visible, repérée par sa date `data-st-row`, ou la date restante la plus proche si elle a été supprimée) reprend sa place à l'écran après l'affichage du message, puis reste dégagé du header collant ; un contrôle de remplacement est toujours montré, un contrôle laissé hors de l'écran ne fait pas défiler la page. Une sélection de texte dans un tableau gardé est rétablie, ainsi que le défilement horizontal d'un tableau modifié. Les gestes en cours (chaque pointeur, et Espace/Entrée, suivis séparément) sont terminés avant le remplacement, qui attend le dernier relâchement, pour que le clic ne soit pas perdu ; cette attente est bornée à 5 s et levée si la fenêtre perd le focus. Les deux liens « Enregistrer une nuit » (en-tête et état vide) partagent `data-st-focus`. Une réponse dépassée par une notification plus récente est écartée au profit de la relecture suivante ; l'heure annoncée est celle du dernier score reçu au départ de la requête, et une relecture identique ne modifie ni l'heure ni l'annonce. Le conteneur est repéré par `data-st-dash`. Chart.js est chargé à la volée si la première nuit arrive pendant que l’état vide est affiché.

Un échec du recalcul est journalisé, mais n’annule pas l’enregistrement.

**Générer un rapport** : `IReportService` réserve 1 crédit et met la génération en file ; `ReportGenerator` calcule les chiffres, fait rédiger le texte par `IAiReportWriter`, produit le PDF, puis termine le rapport et débite le crédit dans une même transaction. Voir [rapports.md](rapports.md).

**Traitements longs** (rapports, envois) : `IBackgroundTaskQueue.EnqueueAsync` les exécute hors de la requête, une portée DI par tâche, avec un journal de chaque échec.

**Connexion** :
- Les pages Razor utilisent le cookie Identity.
- Le client React obtient un jeton par authorization code + PKCE auprès de Duende IdentityServer, hébergé dans l’app, qui renvoie vers la même page de connexion.
- `/api` n’accepte que les jetons. Voir [authentification.md](authentification.md).

## Configuration

| Section | Rôle | Guide |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | Base SQL Server (obligatoire) | [setup-base-de-donnees.md](setup-base-de-donnees.md) |
| `Scoring` | Barème du score, validé au démarrage | [scoring/hypotheses-v0.md](scoring/hypotheses-v0.md) |
| `Smtp` | Envoi de courriels (facultatif) | [setup-courriel.md](setup-courriel.md) |
| `Reports` | Dossier des PDF des rapports | [rapports.md](rapports.md) |
| `IdentityServer`, `Duende:IdentityServer:LicenseKey` | Clients, clés de signature, licence | [authentification.md](authentification.md) |
| `DataProtection:KeysDirectory` | Clés de chiffrement des cookies en conteneur | [deploiement.md](deploiement.md) |

Une clé inconnue dans `Scoring` ou `Smtp` bloque le démarrage : une faute de frappe ne passe pas inaperçue.

## Client React

`frontend-react/` reprend le tableau de bord en consommant `/api/dashboard`. Il réutilise les CSS de `wwwroot` et les traductions des `.resx`. Voir [frontend-react/README.md](../frontend-react/README.md).

## Tests

`backend-dotnet/sleeptracker/sleeptracker.Tests/` (xUnit) :

| Dossier | Ce qui est testé |
|---|---|
| `Scoring/` | Calcul du score (barème, bornes, déterminisme), recalcul après un changement, configuration du barème |
| `Validation/`, `Identity/` | Règles de saisie, inscription (transaction, 10 crédits offerts) |
| `Dashboard/`, `Articles/`, `Equipment/` | Services de lecture, filtrés par utilisateur |
| `Api/` | App complète (`WebApplicationFactory`, SQLite en mémoire) : codes HTTP, ProblemDetails, isolation entre utilisateurs, OpenAPI, `/health`, flux PKCE, client MCP |
| `Integration/` | Fonctions critiques par l’app complète (pages Razor, `/api`, file de tâches) : inscription et 10 crédits, isolation entre utilisateurs, recalcul du score, 1 crédit par rapport malgré un double clic, webhook Stripe signé et idempotent. Chaque test a été vérifié en retirant la règle qu’il protège. |
| `Account/` | Profil (recalcul des scores), export limité à l’utilisateur, suppression (cascade et anonymisation) |
| `Reports/` | Rapports : crédit réservé puis débité une fois, échec sans débit, chiffres, texte de démonstration, adaptateur HTTP Ollama et essais locaux facultatifs FR/EN/ES |
| `Email/`, `Background/`, `Hubs/` | Courriel (dont un envoi réel vers Mailpit s’il tourne), file de tâches, notifications SignalR |
| `Architecture/` | Règles de dépendances ci-dessus |

La CI (`.gitlab-ci.yml`) compile en Release et lance tous les tests sur chaque Merge Request et sur `main`. Le job `frontend_build` y vérifie aussi le client React (`npm ci`, `npm run lint`, `npm run build`, image Node 24, cache npm par `package-lock.json`) quand `frontend-react/`, les `.resx` (source des traductions), `wwwroot/css` (feuilles importées par le client) ou `.gitlab-ci.yml` changent : une erreur ESLint ou TypeScript fait échouer la Merge Request.
