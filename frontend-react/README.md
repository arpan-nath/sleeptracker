# Client React de SleepTrack

Client React 19, TypeScript et Vite, avec des écrans portés depuis Razor (API : voir [documentation/api.md](../documentation/api.md)) :

- le tableau de bord (issue #44), `/app/`, comme `/Dashboard`, à partir de `GET /api/dashboard` ;
- le suivi du sommeil (issue #61), `/app/tracking`, comme `/Tracking` : saisie, modification et suppression d'une nuit avec `/api/sleep-entries`, aperçu de la durée avec `/api/sleep-entries/duration`.
- les rapports, `/app/reports`, comme `/Reports` : demande de génération, suivi en direct, courriel, résumé hebdomadaire et PDF avec `/api/reports`.
- le profil, `/app/profile`, comme `/Identity/Account/Manage` : profil, fuseau horaire, objectif de sommeil, langue et objectif personnel avec `/api/account/profile`.
- la candidature rédacteur, `/app/writer-application`, comme `/WriterApplications` : dépôt du CV PDF, état de la candidature et admissibilité avec `/api/writer-applications`.

Le client comprend aussi les écrans Habitudes, Crédits, Articles et Matériel. Les écrans membres gardent leur connexion OpenID Connect ; Matériel reste public, comme l’ancienne page. Depuis Matériel, le menu donne aussi accès au tableau de bord, au suivi, aux habitudes et aux rapports; les pages membres restent protégées par la connexion. La page Rapports charge les données calculées et les rapports enregistrés depuis l’API; la génération, les calculs de scores, les courriels et les PDF restent côté serveur. La page Crédits charge le solde et l’historique depuis l’API, et le serveur crée les sessions Stripe.

Les interfaces Razor restaurées restent disponibles indépendamment. Les logos React restent sous `/app/`, les articles et le matériel sont publics dans React et les clics marchands passent par `/api/equipment/{id}/merchant`. L’inscription conserve un retour local vers l’interface d’origine, y compris le lien de parrainage React.

La navigation n’est pas encore entièrement autonome : les sections de gestion administrative restent dans Razor. L’espace rédacteur, le mot de passe et les données personnelles disposent maintenant de leurs écrans React ; la double authentification reste dans Identity.

## Lancer en développement

Prérequis : l'app ASP.NET démarrée (voir [documentation/setup-base-de-donnees.md](../documentation/setup-base-de-donnees.md)).

```bash
# Terminal 1, depuis backend-dotnet/sleeptracker/
dotnet run --project sleeptracker            # http://localhost:5175

# Terminal 2, depuis frontend-react/
npm install
npm run dev                                  # http://localhost:5173/app/
```

Ouvrir <http://localhost:5173/app/>. Le client se connecte par OpenID Connect (authorization code + PKCE) : sans session, la page renvoie vers la connexion de l'app (compte de démonstration : `demo@sleeptracker.local`), puis revient au tableau de bord avec un jeton d'accès gardé en mémoire. Voir [documentation/authentification.md](../documentation/authentification.md).

Le client est servi sous `/app/`. Vite ne relaie vers l'app ASP.NET que ce dont le client a besoin (`vite.config.ts`) : `/api`, `/hubs` (SignalR), OpenID Connect (`/connect`, `/.well-known`), les écrans d'authentification partagés (`/Identity`, `/Culture`) et leurs ressources (`/css`, `/js`, `/lib`, `/img`, `favicon.ico`). Le navigateur ne voit qu'une seule origine : la connexion, l'échange du code et l'API fonctionnent sans CORS. Les pages Razor (`/Dashboard`, `/Tracking`…) ne sont **pas** relayées : elles s'ouvrent sur le port du backend (5175), pour ne jamais être confondues avec les écrans React. Pour une autre adresse de l'app : `SLEEPTRACK_BACKEND=http://localhost:5000 npm run dev`.

**Depuis Visual Studio, choisir le profil de lancement `http`** (liste à côté du bouton ▶), pas `https`. Avec le profil `https`, l'app redirige `http://localhost:5175` vers `https://localhost:7073` (`UseHttpsRedirection`) : le navigateur suit la redirection vers une autre origine et les appels à `/api` échouent (« Vos nuits n'ont pas pu être chargées »).

| Commande | Rôle |
|---|---|
| `npm run dev` | Serveur de développement avec rechargement à chaud. |
| `npm run build` | Vérification TypeScript, puis compilation dans `dist/` (servie sous `/app/`). |
| `npm run lint` | ESLint. |

La CI GitLab lance `npm ci`, `npm run lint` et `npm run build` (job `frontend_build`) sur chaque Merge Request qui touche `frontend-react/`, les `.resx`, `wwwroot/css` ou `.gitlab-ci.yml`, et sur `main` : une erreur de lint ou de compilation bloque la fusion. Lancer les deux commandes avant de pousser.

## Organisation

L’écran Matériel est accessible aux visiteurs sans connexion. Son catalogue passe par GET /api/equipment ; ses filtres multisélection restent dans l’adresse et les clics marchand passent par la route API de suivi.

| Fichier | Rôle |
|---|---|
| `src/api/reports.ts` | Contrats et appels authentifiés pour lire, créer et suivre les rapports, envoyer un courriel, gérer le résumé hebdomadaire et ouvrir le PDF. |
| `src/api/profile.ts`, `src/profile/Profile.tsx` | Profil React et mise à jour via le service de compte, avec les mêmes catalogues de fuseaux et d'objectifs que l'inscription. |
| `src/api/writerApplications.ts`, `src/writer-application/WriterApplication.tsx` | État et dépôt multipart de la candidature ; la validation du PDF, la confidentialité, les délais et les limites restent contrôlés par le serveur. |
| `src/reports/Reports.tsx` | Rapports : période, solde et crédits réservés, historique, résumé hebdomadaire, analyse, comparaisons d’habitudes, recommandations et PDF. |
| `src/reports/ReportChart.tsx` | Graphique des scores par nuit et prise en compte du thème clair/sombre et du mouvement réduit. |
| `src/reports/useReportLive.ts` | Écoute `ReportUpdated` sur `/hubs/score`; la page relit le rapport et le solde après la génération. |
| `src/api/credits.ts` | Contrats et appels authentifiés du solde, de l’historique et de la création d’une session Stripe. |
| `src/credits/Credits.tsx` | Crédits : solde, forfaits, lien de parrainage, historique et états de retour du paiement. |
| `src/credits/common.ts` | Charge la feuille de style partagée de l’ancienne page Crédits Razor. |
| src/equipment/Equipment.tsx | Catalogue public, filtre multisélection partageable et liens marchand suivis. |
| `src/auth/auth.ts` | Connexion OpenID Connect (`oidc-client-ts`) : authorization code + PKCE, retour sur `/app/callback`, jeton en mémoire seulement. |
| `src/api/apiFetch.ts` | Appel commun à l'API : `Authorization: Bearer <jeton>`, reconnexion sur 401, `ApiError` avec les erreurs par champ (`fieldErrors`) et leurs codes (`codes`). |
| `src/api/dashboard.ts` | Contrat de `DashboardDto` et `getDashboard(period)`. |
| `src/api/sleepEntries.ts` | Contrats de `SleepEntryDto`, `SleepEntryRequest` et `SleepDurationDto` ; liste, création, modification, suppression et aperçu de la durée. |
| `src/tracking/Tracking.tsx` | Le suivi du sommeil : formulaire (saisie et modification sur place), aperçu de la durée, dernier score, historique, confirmation de suppression. Erreurs de l'API sous chaque champ : 409 sous la date, 400 et 422 sous le champ nommé, avec les messages localisés du serveur. |
| `src/router.ts` | Navigation sans rechargement entre le tableau de bord, le suivi, les habitudes, les rapports, les crédits, les articles et Matériel ; conserve les filtres et la sélection dans l’adresse. |
| `src/usePageStyles.ts` | Ajoute la feuille de l’écran affiché seulement, comme `@section Styles` dans Razor. |
| `src/api/equipment.ts` | Contrat et lecture publique du catalogue via `GET /api/equipment`. |
| `src/equipment/Equipment.tsx` | Catalogue public, filtres multisélection partageables et liens marchand suivis par API. |
| `src/dashboard/Dashboard.tsx` | La page : en-tête et période, indicateurs, dernier score, graphiques, dernières nuits, objectifs, crédits, état vide, chargement et erreur. |
| `src/dashboard/charts.ts` | Les trois graphiques Chart.js, portés de `wwwroot/js/pages/dashboard.js`. Couleurs lues dans les tokens, reconstruites au changement de thème. |
| `src/dashboard/useScoreLive.ts` | Hub SignalR `/hubs/score` (jeton dans `?access_token=`) : à chaque `ScoreUpdated`, la page relit ses chiffres auprès du serveur et annonce « Score mis à jour à HH:MM ». |
| `src/i18n/` | Langue (FR par défaut, EN, ES ; choix gardé dans `localStorage["st-lang"]`), formats (« 7 h 25 », « samedi 21 novembre ») et textes. |
| `src/App.tsx`, `src/theme.ts`, `src/shell/` | Coque React, navigation membre ou publique, langue et thème clair / sombre via `data-bs-theme` et `localStorage["st-theme"]`. |
| `src/App.tsx`, `src/ScreenLoadError.tsx` | Chaque écran est chargé à la demande (`React.lazy`, issue #69) : le premier chargement ne contient que la coque, Chart.js et SignalR ne sont ajoutés que sur les écrans qui les utilisent. Si le fichier d'un écran ne se télécharge pas, un message propose de recharger la page. |

## Règles suivies

- **Aucun calcul de score ni de moyenne** dans le client : tout vient du serveur.
- **Styles** : les feuilles de l'app Razor elles-mêmes : `wwwroot/css/variables.css`, `components.css` et `layout.css`, importées par `src/main.tsx`, puis la feuille de l'écran affiché (`usePageStyles`). Il n'y a pas de troisième copie des tokens : un changement de token s'applique aux deux clients. `src/styles/app.css` ne contient que les états de chargement et d'erreur et les liens de l'en-tête, en tokens seulement.
- **Textes** : `src/i18n/messages.ts` reprend les traductions de `Resources/SharedResource.{fr,en,es}.resx`, avec la même clé (le texte anglais). Pour un nouveau texte présent dans l'app Razor, recopier sa traduction depuis les trois `.resx`. Les textes propres au client sont à la fin de chaque langue.
- **Accessibilité** : un seul `<h1>`, `<main id="main">`, lien d'évitement, tableau de données sous chaque graphique, statut `role="status"` pour les mises à jour en direct, animations des graphiques coupées avec `prefers-reduced-motion`.

## Langue des messages d'erreur

`apiFetch` envoie `Accept-Language` selon la langue choisie dans le client, sans cookie (`credentials: 'omit'`). Seul le changement de mot de passe joint le cookie de l'app (`apiFetchWithSession`) : le serveur doit le recevoir pour le renouveler, sinon l'usager est déconnecté au rechargement (issue #91). Pour ce seul appel (`PUT /api/account/password`), `Accept-Language` passe avant le cookie de langue de l'app Razor : les messages restent dans la langue du client. Partout ailleurs, le cookie reste prioritaire.

## Hors périmètre

- Hébergement de `dist/` en production.

### Pages publiques autonomes (#86)

`/app/home` et `/app/privacy` reprennent le contenu, les traductions et les styles des vues Razor. L’accueil utilise `GET /api/home` pour les forfaits actifs et la configuration du score, issus des services existants. Ses animations sont nettoyées à chaque démontage React. Les logos et le lien Confidentialité restent dans React ; les connexions et inscriptions passent encore par Identity avec une URL de retour locale. Le lien « Mes données » ouvre désormais le compte React.

### Administration React : vue d’ensemble (#86)

`/app/admin` charge le cadre administratif, les compteurs et l’activité récente via `/api/admin/overview`. Les statistiques passent par `/api/admin/statistics` : regroupement jour/semaine/mois/année, aucune comparaison, période précédente ou intervalle personnalisé. Les écarts et moyennes sont calculés par le service backend ; le client les formate seulement. Les séries indisponibles restent absentes ou affichées « — », sans devenir des zéros. Le rôle matériel seul ne voit pas de statistiques par période, comme dans Razor.

Les filtres se mettent à jour automatiquement. Les réponses périmées sont ignorées, les erreurs de dates apparaissent sous les champs et les graphiques ont un tableau accessible. Les textes FR/EN/ES et les feuilles `admin.css` / `admin-audit.css` sont repris de Razor. Les composants Chart.js libèrent leurs observateurs et graphiques au démontage.

Reste à porter : la synthèse IA avec aperçu/export PDF. Les sections de gestion et le journal d’audit ont leurs routes React autonomes ; cela ne signifie pas encore que toute l’administration est terminée.

Validation de ce morceau : build et lint React, tests d’intégration des API/statistiques. Le parcours anonyme a été vérifié jusqu’à Identity ; le contrôle visuel connecté (375/1280 px, clair/sombre) reste à effectuer avec une session administrative.

### Gestion des articles dans React (#86)

`/app/admin/articles` reprend la liste Razor : recherche sur validation du bouton, filtres immédiats d’état/type, pagination et retour au contexte de liste après édition, examen ou suppression. Les routes `/new` et `/{id}/edit`, `/{id}/review`, `/{id}/delete` restent dans React. Le menu et le raccourci des soumissions de la vue d’ensemble utilisent ces routes.

`/api/admin/articles` est réservé à `AdminArticle` et `SuperAdmin`, avec jeton et rôles relus en base. Création, édition, publication, dépublication, suppression et examen réutilisent les services Razor et leur audit. Le formulaire est partagé avec le rédacteur ; les articles nécessitant un examen ne passent jamais par l’édition administrative ou la publication directe. Le jeton de soumission protège les décisions périmées et un administrateur ne peut pas approuver sa propre soumission.

Le client affiche le texte sans interpréter de HTML et demande une confirmation sur une page dédiée avant suppression. Les erreurs de formulaire sont liées aux champs. Les styles et traductions viennent des versions Razor existantes.

Validation : tests d’intégration API (droits, cycle CRUD/publication, doublon de slug, validation, relecture), build et lint React. La vérification visuelle connectée demeure à effectuer : les navigateurs de test arrivent sur Identity sans session admin.

### Gestion du matériel dans React (#86)

`/app/admin/equipment` affiche le catalogue administratif : recherche sur bouton, filtre immédiat de catégorie, pagination, ordre d’affichage et total des clics. Les routes `/new`, `/{id}/edit` et `/{id}/delete` conservent le contexte de liste au retour. Le menu et le raccourci « Catalogue de matériel » restent dans React.

`/api/admin/equipment` est réservé à `AdminMateriel` et `SuperAdmin`. Les commandes réutilisent `IAdminEquipmentService`, sa validation et son audit. Seuls les champs du formulaire Razor sont acceptés : nom, description, catégorie, ordre, lien affilié et image. Une modification ne peut pas réinitialiser le compteur ni modifier les indicateurs de mise en avant ou de commandite. La suppression demande une confirmation sur une page dédiée.

Les styles sont ceux de `admin-equipment.css` et les textes FR/EN/ES viennent des ressources Razor. Les erreurs sont affichées sous les champs avec un résumé accessible. Le changement de langue recharge les catégories sans écraser la saisie.

Validation : 44 tests ciblés matériel réussis, build/lint React. La vérification visuelle avec un compte administratif reste à réaliser (375/1280 px et clair/sombre) ; aucune session admin n’était disponible dans les navigateurs de test. Redémarrer le backend pour charger les nouvelles API.


### Gestion des utilisateurs dans React (#86)

`/app/admin/users` propose la recherche sur bouton, les filtres immédiats de rôle/statut et la pagination. La fiche `/{id}` affiche les rôles et les actions permises, les crédits, les rapports récents et l’historique d’audit autorisé. Le retour garde les filtres de la liste. Les liens vers un compte depuis l’activité récente restent dans React.

`/app/admin/users/new` crée un compte sans changer la session de l’administrateur. AdminUtilisateur ne crée que des User ; SuperAdmin dispose des rôles proposés par le service existant. Les champs personnels sont masqués et désactivés pour les comptes administratifs purs. Les validations sont présentées sous les champs, avec les traductions de Razor FR/EN/ES.

Les API `/api/admin/users` réutilisent les services de gestion/création existants. Elles relisent les permissions, protègent contre l’auto-suspension et le retrait de son propre rôle SuperAdmin, et exigent une confirmation protégée de 15 minutes pour ses propres changements de rôles ou l’attribution de rôles privilégiés. La confirmation est liée à l’acteur, au compte, à l’action et à la version du compte. Aucun jeton de confirmation ni mot de passe n’est conservé dans le stockage du navigateur. Après un changement de ses propres rôles, React reprend l’authentification pour obtenir un JWT à jour.

Validation : 56 tests ciblés utilisateurs/création, build et lint React. Le lien « Tout voir » ouvre maintenant le journal complet React, filtré par courriel. La vérification visuelle authentifiée (clair/sombre, 375/1280 px, clavier) reste à faire ; aucune session admin n’était disponible dans le navigateur de test. Redémarrer le backend avant les essais pour charger les nouvelles API.

### Journal d’audit complet dans React (#86)

`/app/admin/audit` reprend le journal Razor : recherche par courriel sur bouton ; filtres immédiats de rôle actuel (acteur ou compte touché), catégorie, type d’événement, action et dates UTC inclusives ; pagination de 20 événements. Les filtres sont conservés dans l’URL, y compris après un passage dans une fiche utilisateur. « Effacer les filtres » garde sa place, même désactivé.

Le tableau partagé affiche une colonne « Type d’événement » avec les couleurs et libellés de Razor. Les couleurs décrivent l’impact d’une action, pas un incident de sécurité. Les entrées sont localisées par `AdminAuditFormatter` ; aucun calcul de portée ou de classement n’est dupliqué dans React. Les comptes supprimés et événements sans auteur conservent leur présentation existante.

`GET /api/admin/audit` et `GET /api/admin/audit/options` exigent le JWT et les rôles d’audit relus en base. AdminUtilisateur reste limité à UserManagement ; SuperAdmin et GestionnaireAdministrateur peuvent consulter toutes les catégories. Les dates invalides ou inversées renvoient des erreurs par champ. Les filtres inconnus sont refusés. Les lectures React transmettent explicitement FR/EN/ES et omettent les cookies pour que la langue du journal reste indépendante du cookie Razor.

Validation : tests ciblés API/service/HTTP d’audit, build et lint React. Le rendu authentifié en clair/sombre à 375/1280 px et la navigation clavier restent à vérifier avec un compte administratif. Aucun changement de design, de modèle de données ni de service métier ; aucun accès au journal ajouté aux autres rôles. Redémarrer le backend avant de tester les nouveaux endpoints.

### Revue des candidatures dans React (#86)

`/app/admin/writer-applications` reprend la liste Razor : candidatures en attente en premier, recherche par courriel sur bouton, filtre immédiat de statut et pagination. La fiche `/{id}` affiche la motivation, le rang de candidature du compte et le motif d’un éventuel refus. Le retour conserve les filtres et la page de liste. Le menu et le raccourci des candidatures en attente restent dans React.

La route `/{id}/accept` confirme l’acceptation avant toute mutation. Le refus exige un motif de 1 à 2000 caractères, avec erreur sous le champ. Les deux décisions passent par `IWriterApplicationService` : contrôle du rôle et du compte actif, interdiction de décider sa propre candidature, décision unique, audit et suppression atomique du CV. Une acceptation attribue le rôle Redacteur et renouvelle les marqueurs de sécurité du candidat. Si un collègue a déjà décidé, React relit la décision enregistrée sans la remplacer.

`/api/admin/writer-applications` est réservé à AdminUtilisateur et SuperAdmin. Le CV est téléchargé par appel authentifié vers `/{id}/cv`, jamais par une URL contenant un jeton et jamais inclus dans les DTO. Le téléchargement est privé, sans cache, et n’est plus disponible après la décision. React libère l’URL temporaire du document. Les messages et styles viennent de Razor ; les requêtes transmettent explicitement FR/EN/ES sans le cookie de langue Razor.

Validation : 49 tests ciblés de candidatures (API/services/HTTP), build et lint React réussis. À vérifier manuellement avec une session admin : clair/sombre, 375/1280 px, clavier, CV, refus, confirmation d’acceptation et retour à la liste filtrée. Redémarrer le backend pour charger les nouvelles API. Aucun push effectué par cette étape.
