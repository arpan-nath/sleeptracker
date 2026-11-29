# Services et DTO du backend

Le backend conserve un seul projet ASP.NET Core. Les contrôleurs MVC et les futurs contrôleurs API partagent les services applicatifs et leurs DTO. Ce guide décrit les contrats existants après le rangement de l’issue #29 ; les routes JSON destinées à React restent à implémenter.

## Organisation

Dans `backend-dotnet/sleeptracker/sleeptracker/` :

| Dossier | Responsabilité |
| --- | --- |
| `Models/` et `Enums/` | Entités persistées et types métier. |
| `Data/` et `Migrations/` | Configuration EF Core et évolution de la base. |
| `DTOs/` | Commandes d’entrée, données de sortie et résultats des services. |
| `Services/` | Validation métier, accès aux données et orchestration. |
| `ViewModels/` | Modèles de formulaires et de pages MVC. |
| `Controllers/Mvc/` | Adaptation HTTP et affichage Razor. |
| `Areas/Identity/Pages/Account/` | Pages Identity, connexion et déconnexion. |

Les contrats partagés `FieldError` et `SaveResult<TStatus>` sont dans `DTOs/Common/`. Les statuts propres au sommeil et aux habitudes sont rangés avec leurs DTO. `RegistrationRules` reste dans les services : il contient les règles d’inscription, pas des données à transmettre.

## Services disponibles

Ces services sont déjà enregistrés dans `Program.cs`.

| Interface | Opérations et contrats |
| --- | --- |
| `ISleepTrackingService` | Lire les nuits (`SleepEntryDto`), créer ou modifier avec `SaveSleepEntryCommand`, supprimer, calculer une durée (`SleepDurationDto`). |
| `IHabitService` | Lire les journées (`HabitEntryDto`), créer ou modifier avec `SaveHabitEntryCommand`, supprimer. |
| `IDashboardService` | Lire un `DashboardDto` pour un utilisateur, une période et une date de fin. |
| `IArticleService` | Lire la liste filtrée des articles publiés (`ArticleListDto`) et un article par slug (`ArticleDetailDto`). |
| `IEquipmentService` | Lire le matériel, éventuellement filtré par catégorie (`EquipmentListDto`). |
| `ISleepScoreService` | Calculer et enregistrer un score, lire les scores d’une période (`SleepScoreDto`), recalculer tous les scores d’un utilisateur. |
| `IRegistrationService` | Créer un compte avec `RegisterAccountCommand` et retourner `RegistrationResult`. |
| `IPaymentService` | Créer une session Checkout et traiter le webhook signé (`CheckoutDto`, `WebhookResult`). Namespace `sleeptracker.Services.Payments`. |
| `ICreditService` | Lire le solde, l’historique personnel et les forfaits actifs (`CreditOverviewDto`). |
| `IUserClock` | Obtenir la date du jour dans le fuseau de l’utilisateur. |
| `IEmailSender` | Envoyer un `EmailMessage` (texte, HTML et pièces jointes optionnels) et obtenir un `EmailSendStatus`. Voir [le guide du courriel](setup-courriel.md). |
| `IBackgroundTaskQueue` | Mettre en file un traitement long, exécuté hors de la requête HTTP. Voir « Tâches en arrière-plan » plus bas. |
| `IReportService` | Page « Mes rapports » (`ReportsPageDto`), demande d’un rapport (`ReportRequestResult`), envoi par courriel (`ReportEmailStatus`), PDF d’un rapport terminé (`ReportFileDto`). Namespace `sleeptracker.Services.Reports`. Voir [le guide des rapports](rapports.md). |
| `IAccountService` | Profil (`ProfileDto`, `UpdateProfileCommand`), export JSON des données personnelles (`PersonalDataFileDto`), suppression du compte (`AccountDeletionStatus`). Namespace `sleeptracker.Services.Account`. Voir [le guide du compte](compte.md). |
| `IAiReportWriter` | Rédiger le résumé et les recommandations d’un rapport à partir de `ReportScoresDto` (`ReportRecommendationsDto`). Fournisseur Ollama local configurable (#46), projection des statistiques agrégées uniquement ; démonstration selon l’environnement sans activation explicite. Namespace `sleeptracker.Services.Reports.Ai`. |

Les interfaces de suivi, de tableau de bord, d’articles, de matériel et d’horloge utilisent le namespace `sleeptracker.Services`. Les interfaces de scores, d’inscription, de courriel et de tâches en arrière-plan utilisent respectivement `sleeptracker.Services.Scoring`, `sleeptracker.Services.Identity`, `sleeptracker.Services.Email` et `sleeptracker.Services.Background`.

`ISleepScoreCalculator` est le moteur de calcul métier. Il travaille sur les modèles en interne ; les contrôleurs utilisent les services applicatifs. Les hypothèses de calcul sont décrites dans [le barème v0](scoring/hypotheses-v0.md).

## Écriture du sommeil et des habitudes

`SaveAsync(userId, command)` crée une entrée lorsque `command.Id` vaut `null`, et modifie l’entrée correspondante sinon. La date d’une nuit est celle du réveil. Une seule nuit et une seule journée d’habitudes sont permises par utilisateur et par date.

Les services valident les commandes avant toute écriture et retournent un `SaveResult<TStatus>` :

| Statut | Signification |
| --- | --- |
| `Saved` | Entrée enregistrée. |
| `InvalidInput` | Commande invalide ; consulter `Errors`. |
| `InvalidDuration` | Sommeil uniquement : durée réelle invalide ; consulter `Errors`. |
| `DuplicateDate` | Une autre entrée existe déjà pour cette date. |
| `NotFound` | L’entrée à modifier n’existe pas pour cet utilisateur. |

Chaque erreur contient `Field` (nom du champ), `Code` (identifiant exploitable par le client) et `MessageKey` (clé de localisation). Un champ vide désigne une erreur globale. Pour l’inscription, les erreurs venant d’Identity peuvent contenir une description déjà localisée dans `MessageKey` : le client doit s’appuyer sur `Code` pour sa logique.

Les lectures individuelles retournent `null` et les suppressions retournent `false` lorsque l’entrée est introuvable pour l’utilisateur. Les statuts `DuplicateDate` et `NotFound` peuvent avoir une liste d’erreurs vide : il faut toujours lire `Status`.

Les services de suivi déclenchent déjà le recalcul des scores et les notifications SignalR après une modification. Le contrôleur ne doit pas les déclencher une deuxième fois. L’entrée peut être enregistrée même si le recalcul échoue : cet échec est journalisé et ne transforme pas l’enregistrement en échec.

## Tâches en arrière-plan

`IBackgroundTaskQueue.EnqueueAsync(name, work)` ajoute un traitement à une file en mémoire et retourne aussitôt son identifiant, sans attendre l’exécution. `QueuedTaskWorker` (un `BackgroundService`) exécute les tâches une à une :

- chaque tâche reçoit un `IServiceProvider` venant d’une portée DI créée pour elle seule : y résoudre ses services (`ApplicationDbContext`, `IEmailSender`…). Ne jamais capturer dans le délégué un service de la requête ni le `HttpContext`, qui n’existent plus quand la tâche s’exécute ;
- une tâche qui lève une exception est journalisée en `Error` avec son nom et son identifiant (`Tâche report-pdf (…) en échec.`), puis la suivante s’exécute : une erreur n’arrête ni le service ni l’app ;
- le `CancellationToken` reçu est annulé à l’arrêt de l’app ;
- `name` est un nom court du traitement (ex. `report-pdf`) : il apparaît dans les journaux, donc aucune donnée personnelle.

```csharp
var taskId = await queue.EnqueueAsync("report-email", async (services, ct) =>
{
    var sender = services.GetRequiredService<IEmailSender>();
    var status = await sender.SendAsync(message, ct);
    // lire status : Failed est déjà journalisé par IEmailSender
}, cancellationToken);
```

La file garde au plus 100 tâches ; au-delà, `EnqueueAsync` attend qu’une place se libère. Elle est en mémoire : les tâches non exécutées sont perdues à l’arrêt de l’app (un avertissement donne leur nombre). Une file persistante ne serait utile qu’avec plusieurs instances de l’app.

## Inscription

`IRegistrationService` valide la commande puis crée, dans une transaction, le compte, son rôle `User`, ses préférences et les 10 crédits de bienvenue. `RegistrationResult.Succeeded` indique la réussite ; `UserId` fournit alors l’identifiant créé.

Le service ne connecte pas le compte. La page Identity actuelle effectue ensuite la connexion et la mise à jour de la dernière connexion. Le client React passe par cette même page, via Duende IdentityServer (voir [l’authentification](authentification.md)). Ne pas journaliser la commande d’inscription ni ses mots de passe.

## Responsabilités des contrôleurs API

Les contrôleurs de `Controllers/Api/` (issue #43, voir [le guide de l’API](api.md)) appliquent ces règles ; tout nouveau contrôleur API doit les suivre.


1. Authentifier les opérations personnelles et obtenir `userId` depuis l’identité authentifiée, jamais depuis une valeur libre fournie par React. Les services filtrent leurs requêtes par cet identifiant, mais n’authentifient pas l’appelant.
2. Convertir les données HTTP en commandes et appeler le service correspondant. Les dates et heures mal formées doivent être rejetées lors de la lecture de la requête.
3. Traduire les résultats en réponses HTTP et définir un format d’erreurs commun. Les DTO de services ne fixent encore ni les routes ni les codes HTTP.
4. Pour le tableau de bord, obtenir `today` avec `IUserClock`. Le service accepte 7, 30 ou 90 jours et remplace toute autre valeur par 7 avant de calculer la période. `DashboardPeriods` expose les choix partagés ; le DTO retourné indique la période effectivement utilisée.
5. Protéger les opérations administratives par rôle. Le recalcul complet actuel est réservé au rôle `SuperAdmin` dans `AdminScoresController`.
6. Transmettre le `CancellationToken` de la requête aux méthodes asynchrones des services. Le suivi du sommeil, les habitudes et l’horloge le transmettent aux accès EF Core ; les écritures de suivi le transmettent aussi au recalcul des scores. Une annulation après l’enregistrement ne revient pas sur les données déjà enregistrées et peut interrompre le recalcul ou la notification : relire les données avant de réessayer une écriture dont le résultat est incertain.

`CalculateDurationAsync` fournit un aperçu de durée ; la validation complète d’une nuit a lieu dans `SaveAsync`. L’endpoint d’aperçu (`GET /api/sleep-entries/duration`) vérifie ses paramètres avec les mêmes bornes que l’enregistrement.

## Travail restant au-delà du rangement

Les nuits, les habitudes et le tableau de bord sont exposés sous `/api` (voir [le guide de l’API](api.md)). Ces routes exigent un jeton d’accès émis par Duende IdentityServer (voir [l’authentification](authentification.md)).

Le service de lecture des crédits est disponible : historique trié par date décroissante puis identifiant décroissant, solde issu de la première transaction, forfaits actifs lus depuis `CreditPackage`. Sans transaction, le solde vaut zéro. Les identifiants vides sont refusés ; l’appelant doit fournir l’identité authentifiée.

Le backend Stripe Checkout, le webhook de crédit et la migration de la contrainte de type sont implémentés dans l’issue #36. Voir [la configuration Stripe de test](stripe-mode-test.md). La page Razor `/Credits` affiche le solde, les forfaits actifs et l’historique. Son formulaire protégé par antiforgery ouvre Stripe ; les retours de paiement n’annoncent pas de crédit à partir de l’URL seule. Les services de rapports et de gestion du profil restent à développer. Le crédit de bienvenue et la lecture du solde dans le tableau de bord existent déjà. Les services d’articles et de matériel couvrent la consultation publique ; leurs opérations d’administration et d’interaction restent à compléter selon les issues correspondantes.

## Vérification

Depuis la racine du dépôt :

```bash
dotnet test backend-dotnet/sleeptracker/sleeptracker.slnx --configuration Release --no-restore
```

Exécuter préalablement `dotnet restore` sur la solution si les dépendances n’ont pas encore été restaurées. Les tests actuels couvrent notamment la validation des commandes, l’isolation des données par utilisateur, les scores et la transaction d’inscription.
