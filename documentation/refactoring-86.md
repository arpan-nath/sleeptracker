# Refactoring #86 — deux interfaces autonomes (Razor et React)

Document de relais entre agents. À mettre à jour à chaque commit qui fait avancer le plan.
Dernière mise à jour : 2026-12-06, étape 8, compteur de caractères ajouté (`02f6508`).

## Objectif

Deux interfaces complètes et autonomes sur un backend et des services métier communs :

- **Razor (MVC)** : pages de `main`, servies par ASP.NET, fonctionnent sans Vite.
- **React** (`frontend-react/`, sous `/app/`) : ses propres écrans, routes et composants ; ne parle au backend que par
  `/api` et SignalR (`/hubs`). Seules exceptions : les écrans d'authentification Identity partagés (voir plus bas).
- Aucune logique métier dupliquée : les contrôleurs API et MVC appellent les mêmes services.

**Ancien piège corrigé** : le proxy Vite ne relaie plus les pages Razor depuis `9b86d85`.
Razor se consulte sur le backend (par défaut `localhost:5175/Dashboard`) ; React sur `localhost:5173/app/`.
La route canonique du tableau de bord React est `/app/` ; `/app/dashboard` ne possède pas d’alias explicite
et conduit désormais à la page introuvable. Une page Razor relayée ne compte jamais comme une fonctionnalité React.

## État des étapes

| # | Étape | État |
|---|-------|------|
| 1 | Restaurer Razor depuis `main` | ✅ Terminé (vues identiques à `main`, commits `fbab855`, `c5ec87a`, `804a6bb`) |
| 2 | Séparer navigation et retours | ✅ Terminé : inscription (`7d7406d`), déconnexion React → React (`81ed35d`), Stripe revient dans l'interface qui a lancé l'achat. Reste lié à l'étape 7 : origine des retours Stripe React en production (voir problèmes connus) |
| 3 | Parcours React publics et usager | ✅ Terminé : accueil (`5e5e223`), confidentialité (`c6571ce`), mot de passe et mes données (`1f75a70`) |
| 4 | Espace rédacteur React | ✅ Terminé : API `97cbb0f`, écrans `969b883` |
| 5 | Administration React | ✅ Fonctionnalités terminées (détail ci-dessous). Vérification de parité fine à faire à l'étape 6 |
| 6 | Vérifier la parité | ✅ Terminé (`7951926`, `d3596da`, `8012945`) : toutes les pages comparées en FR/EN/ES, sauf le détail d'une candidature (aucune donnée) ; clair/sombre, 375/1280 px, clavier et animations réduites vérifiés |
| 7 | Vite, Docker, documentation | ✅ Terminé : proxy Vite limité (`9b86d85`), build React servi par le backend sous `/app` avec liens directs (`c149944`), image Docker avec le client React et documentation (`0dd9d1d`) |
| 8 | Valider les parcours complets | 🟡 En grande partie (détail ci-dessous) : tests de séparation (`f3947b6`), test Razor rétabli (`e336c46`), correctifs `6d793d2` et `ab427ff`. compteur de caractères admin React (`02f6508`). Restent : achat Stripe réel, synthèse IA avec Ollama |

### Détail de l'étape 8

| Parcours | Razor | React | Comment |
|----------|-------|-------|---------|
| Tests Razor de `main` | ✅ | — | Les six fichiers remplacés par des attentes de redirection existent en copie identique (`Razor*Tests`) ; seule assertion Razor encore remplacée (lien marchand de `/Equipment`) rétablie (`e336c46`). Aucun test supprimé ni ignoré |
| Séparation des interfaces | ✅ | ✅ | `InterfaceSeparationTests` (`f3947b6`) : pages Razor (publiques, usager, rédacteur + admin) servies sans build React et sans lien `/app` ni `:5173` ; Vite ne relaie aucune page Razor ; le code React ne lie aucune page Razor ; retours OIDC sous `/app` |
| Connexion selon l'interface | ✅ | ✅ | Correctif `6d793d2` : un admin pur qui se connectait depuis un écran React public arrivait sur `/Admin` (Razor) ; il arrive sur `/app/admin`. Compte mixte : chaque interface garde son retour. Vérifié en direct |
| Rôles mixtes (rédacteur + SuperAdmin) | ✅ | ✅ | En direct : mêmes menus des deux côtés (`/WriterApplications`, `/Writer/Articles`, profil, « Passer à l'administration » ↔ `/app/...`), passage usager ↔ admin dans chaque interface |
| Fiche et acceptation d'une candidature | ✅ | ✅ | En direct (jeu `--seed-manual-writer-applications`) : mêmes textes en FR/EN/ES, acceptation depuis React reflétée dans Razor. Compteur « 0 / 2000 caractères » ajouté en React (`02f6508`) |
| Téléchargements | ✅ | ✅ | CV privé (Razor `/Admin/WriterApplications/{id}/cv`, React `/api/admin/writer-applications/{id}/cv`), rapport PDF (`/Reports/Pdf/...`, `/api/reports/{id}/pdf`), mes données JSON (les deux) : 200 et bon type |
| Compteur de caractères des formulaires admin | ✅ | ✅ | `02f6508` : mêmes compteurs que `admin-validation.js` (article création/modification, revue, matériel, création de compte, refus de candidature) ; comparés en direct champ par champ, mise à jour à la saisie, FR/EN/ES, 375 px en sombre sans débordement |
| Rapport usager (génération, 1 crédit, SignalR) | ✅ | ✅ | Généré depuis React (rédacteur de secours sans Ollama), un seul crédit débité, visible et téléchargeable dans Razor |
| Synthèse IA admin et PDF | ⚠️ | ⚠️ | Correctif `ab427ff` : React envoyait « Day »/« Previous » dans le corps JSON → 400. Maintenant 503 « IA indisponible » comme Razor, faute d'Ollama sur ce poste. Génération réelle et PDF à refaire avec Ollama |
| SignalR | ✅ | ✅ | Nuit ajoutée dans Razor : le tableau de bord React ouvert se met à jour sans rechargement (30 → 31 nuits) |
| Stripe | ⚠️ | ⚠️ | Pas de clés de test sur ce poste : les deux interfaces affichent le même message « achats indisponibles ». Retours testés par tests unitaires (Razor → `/Credits`, React → origine React autorisée, jamais une origine inconnue). Achat réel à faire avec les clés de test |
| React sans Vite | — | ✅ | Backend avec `ReactClient:RootPath` sur `frontend-react/dist` : `/app/admin/writer-applications` chargé depuis `/app/assets/*`, connexion OIDC sur la même origine |
| Razor sans Vite | ✅ | — | Toutes les vérifications Razor faites sur le backend seul (port 5185) |

### Détail de l'étape 5

| Section | API | React |
|---------|-----|-------|
| Infrastructure (politiques API admin, `/api/account/access` ouvert aux admins purs, coque admin) + vue d'ensemble et statistiques | `6b4298d` | `e2060e2` |
| Articles | `92ab801` | `d2d05a5` |
| Matériel | `b515f0b` | `6c943b7` |
| Utilisateurs et rôles (fiche, confirmations de rôle, suspension, création) | `96bf56f` | `c1d91d1` |
| Journal d'audit | `9cf0f07` | `19e3e17` |
| Candidatures de rédacteurs | `c06710a` | `f88c2e3` |
| Synthèse IA et PDF | `06388a1` | `9563347` |

## Décisions d'architecture

- **Authentification** : IdentityServer (Duende) commun. React = client OIDC `sleeptrack-react` (code + PKCE, jeton en
  mémoire). `/api` n'accepte que les jetons (un cookie seul reçoit 401). Déconnexion lancée depuis React : retour
  `<origine>/app/` via `PostLogoutRedirectUris`.
- **Écrans partagés (exception autorisée)** : pages Identity `/Identity/Account/...` (connexion, inscription, mot de
  passe oublié, 2FA, déconnexion, et « Sécurité du compte » / changement de mot de passe d'un admin pur). React y envoie
  par lien complet, avec `ReturnUrl` vers `/app/...`.
- **Politiques API** (`Services/Identity/IdentityServerConfig.cs`, `ApiAuth`) :
  - `ApiUser` : espace usager (`ApiControllerBase`) ; un compte admin pur reçoit 403 + en-tête
    `X-SleepTrack-Space: admin`, et React le renvoie vers `/app/admin`.
  - `ApiAccount` : tout compte actif (ex. `/api/account/access`, qui donne `hasUserSpace` et les sections admin).
  - `ApiAdmin`, `ApiAdminUsers`, `ApiAdminArticles`, `ApiAdminEquipment`, `ApiAdminAudit`, `ApiWriterReview` :
    mêmes rôles que les politiques Razor, **relus en base** à chaque requête (`AdminRoleRequirement`), car le jeton ne
    porte pas les rôles. Base : `Controllers/Api/Admin/AdminApiControllerBase.cs`. Les services refont leurs contrôles.
  - Les actions MVC ne sont jamais utilisées comme API.
- **Profil incomplet** : Razor → `/Identity/Account/Manage` ; React → `/app/profile` (403 `profile_incomplete` côté
  API). L'administration (`/Admin`, `/api/admin`, `/app/admin`) n'exige pas de profil personnel.
- **Espaces** : `AdminSpaceMiddleware` traite `/app/admin` comme administration (pas d'espace usager exigé).
- **Apparence** : React réutilise les feuilles Razor de la page (`usePageStyles(...css?inline)` depuis
  `wwwroot/css/pages`) et garde ses effets propres (ticket 82 : glass, `SkyBackdrop`, animations). L'administration
  React n'a pas l'effet glass (comme Razor). Aucune refonte.
- **Traductions** : clés dans `frontend-react/src/i18n/messages.ts` (FR/EN/ES), reprises des `.resx` (clé = texte
  anglais). Script d'aide utilisé : copie des valeurs `.resx` vers `messages.ts`.
- **Rapport IA admin** : panneau dans la colonne de `AdminLayout` ; la période vient des statistiques affichées
  (`admin/summarySelection.ts`), sinon les 30 derniers jours, comme `_AdminAiReport.cshtml`.

## Correspondance des pages Razor et React

Légende : ✅ migré et vérifié · 🟡 migré, vérification de parité fine à faire (étape 6) · ⛔ manquant · 🔒 écran partagé (exception d'authentification)

| Page Razor | Route React | État |
|------------|-------------|------|
| `Home/Index` | `/app/home` | ✅ |
| `Home/Privacy` | `/app/privacy` | ✅ |
| `Home/StatusCode` (404) | toute adresse inconnue sous `/app/` (publique, comme Razor) | ✅ |
| `Dashboard/Index` (+ expériences `ExperimentsController`) | `/app/` | ✅ |
| `Tracking/Index` | `/app/tracking` | ✅ |
| `Habits/Index` | `/app/habits` | ✅ |
| `Reports/Index` (téléchargements PDF) | `/app/reports` | ✅ |
| `Credits/Index` (Stripe) | `/app/credits` | ✅ |
| `Articles/Index`, `Articles/Details` | `/app/articles`, `/app/articles/{slug}` | ✅ |
| `Equipment/Index` (liens marchands par API) | `/app/equipment` | ✅ |
| `WriterApplications/Index` | `/app/writer-application` | ✅ |
| `WriterArticles/Index`, `Details`, `Edit` | `/app/writer/articles`, `/{id}`, `/new`, `/{id}/edit` | ✅ |
| Identity `Account/Manage/Index` (profil) | `/app/profile` | ✅ |
| Identity `Account/Manage/ChangePassword` | `/app/account/password` (usager) ; page Identity pour un admin pur | ✅ / 🔒 |
| Identity `Account/Manage/PersonalData` | `/app/account/data` | ✅ |
| Identity `TwoFactorAuthentication`, `EnableAuthenticator`, `ShowRecoveryCodes` | `/app/account/two-factor` (API `/api/account/two-factor`, issue #101) ; `LoginWith2fa` reste une page Identity | ✅ |
| Identity `Login`, `LoginWith2fa`, `LoginWithRecoveryCode`, `Register`, `ForgotPassword*`, `ResetPassword*`, `Logout`, `AccessDenied` | page Identity | 🔒 |
| `Admin/Index` (+ `_Statistics`, `_AdminAiReport`) | `/app/admin` | ✅ |
| `AdminArticles/Index`, `Edit`, `Review`, `Delete` | `/app/admin/articles`, `/new`, `/{id}/edit`, `/{id}/review`, `/{id}/delete` | ✅ |
| `AdminEquipment/Index`, `Edit`, `Delete` | `/app/admin/equipment`, `/new`, `/{id}/edit`, `/{id}/delete` | ✅ |
| `AdminUsers/Index`, `Details`, `New`, `ConfirmRole`, `Suspend` | `/app/admin/users`, `/{id}` (confirmations dans la fiche), `/new` | ✅ |
| `AdminWriterApplications/Index`, `Details`, `Accept` | `/app/admin/writer-applications`, `/{id}`, `/{id}/accept` | ✅ (fiche et acceptation comparées en direct à l'étape 8) |
| `AdminAudit/Index` | `/app/admin/audit` | ✅ |
| `AdminScores/Recalculate` (POST sans interface, SuperAdmin) | — | Pas d'écran Razor : hors parité d'interface |

## Méthode de vérification de la parité (étape 6)

Le backend du développeur (port 5175) peut être plus ancien que le code. Pour comparer sur le code de la branche sans
l'arrêter : compiler dans un dossier à part et lancer une seconde instance, avec un Vite séparé.

```powershell
dotnet build backend-dotnet/sleeptracker/sleeptracker -c Debug -o <tmp>\be
$env:ASPNETCORE_ENVIRONMENT='Development'; $env:ASPNETCORE_URLS='http://localhost:5185'
$env:IdentityServer__ReactOrigins__0='http://localhost:5174'
dotnet <tmp>\be\sleeptracker.dll --contentRoot backend-dotnet/sleeptracker/sleeptracker
# autre terminal, dans frontend-react :
$env:SLEEPTRACK_BACKEND='http://localhost:5185'; npx vite --port 5174
```

Un script Playwright ouvre chaque page Razor (sur le backend, `localhost:5185/...`, puisque Vite ne relaie plus Razor) puis son écran React (`/app/...`) avec le
même compte, et compare les textes visibles des titres, libellés, boutons, liens, colonnes et options. Comptes de test
manuels : `test-001` (usager) et `test-003` (rédacteur) @sleeptracker.example, mot de passe `SleepTracker123!`.
Pour l'administration : `admin@sleeptracker.local`, créé au démarrage en développement si `Seed:AdminPassword` est dans les
user-secrets (le script lit ce secret sans l'afficher). Langues : cookie `.AspNetCore.Culture` côté Razor et
`localStorage["st-lang"]` côté React.

Écarts restants acceptés (sans effet) : liens des nuits récentes (`aria-label` complet, seul l'espacement du texte
diffère), bouton « Afficher / Masquer les données » (Razor bascule par CSS, React par état), saut de ligne du titre de
l'accueil, et confirmations de suspension et de rôle affichées dans la fiche du compte côté React (page à part côté
Razor ; mêmes textes et actions).

Vérifications complémentaires (script `a11y`) sur l'administration et l'espace usager : aucun débordement horizontal à
375 et 1280 px en clair et en sombre, focus visible sur les 12 premiers arrêts de tabulation, aucune animation en cours
ni élément masqué avec `prefers-reduced-motion: reduce`.

## Problèmes connus

0. ~~Connexion d'un administrateur pur au client React impossible~~ : corrigé (`d3596da`). `AccountRedirect` renvoyait
   toujours vers `/Admin` après la connexion, ce qui interrompait l'échange OpenID Connect. Le retour vers `/connect/...`
   et `/app/admin` est maintenant suivi (tests `AdminReactLoginTests`).

1. ~~Proxy Vite trop large~~ : corrigé (`9b86d85`). Vite ne relaie plus que `/api`, `/hubs`, `/connect`,
   `/.well-known`, `/Identity`, `/Culture`, `/css`, `/js`, `/lib`, `/img` et `favicon.ico`. Conséquence voulue : en
   développement, les liens Razor du gabarit des pages Identity (en-tête) ne mènent nulle part sur le port 5173 ; ces
   pages sont l'exception d'authentification, et en production tout est sur la même origine.
2. ~~Pas de service React en production~~ : corrigé (`c149944`, `0dd9d1d`). `ReactClient:RootPath` active le
   service du build sous `/app` ; l'image Docker (contexte : racine du dépôt) le fournit. Vérifié sur l'image :
   `/app/admin/users` et `/app/writer/articles/12/edit` reçoivent `index.html`, `/app/assets/*` en cache long.
3. **Retours Stripe React** : le code prend l'origine de la requête si elle figure dans `IdentityServer:ReactOrigins`.
   En production, cette variable doit contenir l'adresse publique (documenté dans `deploiement.md` et
   `stripe-mode-test.md`). Achat de bout en bout toujours à faire : ce poste n'a pas de clés Stripe de test dans les
   user-secrets (étape 8).
4. ~~Pas de page 404 React~~ : corrigé (`public/NotFound.tsx`, écran `notFound`).
5. ~~Entrées mortes vers Razor dans `dashboard/routes.ts`~~ : retirées ; il ne reste que l'API des liens marchands et la
   page Identity de double authentification.
6. **Tests sous Windows** : Smart App Control bloque les DLL fraîchement compilées dans `testhost`. Lancer les tests
   dans Docker (ne pas désactiver Smart App Control, c'est irréversible) :
   ```bash
   docker run --rm -v "<dépôt>:/src:ro" mcr.microsoft.com/dotnet/sdk:10.0 sh -c "mkdir /work && cd /src && tar --exclude=.vs --exclude=bin --exclude=obj --exclude=node_modules --exclude=.git -cf - . | tar -xf - -C /work && cd /work/backend-dotnet/sleeptracker && dotnet test sleeptracker.Tests -c Release"
   ```
   `dotnet build -c Release` fonctionne localement.
7. Les vérifications visuelles en direct ont souvent été faites avec Playwright + API simulée quand le backend lancé
   par le développeur était plus ancien que le code : revérifié sur le backend de la branche à l'étape 8,
   ce qui a révélé le 400 de la synthèse IA (corrigé, `ab427ff`).
8. ~~**Compteur de caractères absent des formulaires d'administration React.**~~ Corrigé (`02f6508`, composant
   `src/forms/CharacterCount.tsx`). Razor (`wwwroot/js/admin-validation.js`)
   ajoute « {0} / {1} caractères » sous chaque champ limité des formulaires `data-st-admin-validate` : article
   (édition et revue), matériel, création de compte, refus d'une candidature. React ne l'affiche pas (clé à reprendre
   des `.resx` : « {0} / {1} characters »).
9. **Synthèse IA et achat Stripe non vérifiés de bout en bout** : pas d'Ollama ni de clés Stripe de test sur ce poste.
   Les deux interfaces affichent le même message d'indisponibilité.
10. **`node_modules` en retard** : `animejs` manquait localement (Vite répondait 500) ; `npm install` l'a ajouté.
    Après un `git pull`, relancer `npm install` dans `frontend-react`.

## Résultats de tests

- Suite complète (Docker) après l'étape 3 : 1224 réussis, 0 échec, 9 ignorés.
- Étape 4 : 25 tests rédacteur réussis. Étape 5 (infrastructure) : 37 tests admin/accès réussis.
- Synthèse IA React (`9563347`) : `npm run build` et `npm run lint` sans erreur ; parcours vérifié avec API simulée
  (génération, restauration, agrandissement, Échap et retour du focus, aperçu PDF, téléchargement `download=true`,
  429 hors de l'accueil, liens de suivi vers `/app/admin/...`, aucun débordement à 375 px et 1280 px, clair et sombre).
- Suite complète (Docker) après `27caad8` : **1286 réussis, 0 échec, 9 ignorés**.
- Après l'étape 7 (Docker) : **1290 réussis, 0 échec, 9 ignorés** ; image `sleeptracker` construite et vérifiée
  (client React, liens directs, ressources, OpenID Connect, pages Identity).
- Proxy restreint (Vite 5174 → backend de la branche) : connexion, changement de langue Identity, écrans React, fonds,
  SignalR (`/hubs/score`) et déconnexion sans réponse en erreur ; `/Dashboard` répond 404 sur le port de Vite.
- Parité (backend de la branche, port 5185) : accueil, confidentialité, articles et détail, matériel, tableau de bord,
  suivi, habitudes, rapports, crédits, candidature, profil, Mes articles (liste, nouveau, détail, modification) :
  mêmes éléments des deux côtés après `7951926`.
- Page 404 React : build et lint OK ; vérifiée en direct (visiteur à 375 px : « Connexion » et « Lire les articles »,
  sans débordement ; membre : « Aller à mon tableau de bord » ; `/app/` reste le tableau de bord).
- Étape 8 (Docker, après `f3947b6`) : **1328 réussis, 0 échec, 9 ignorés** (les 9 : Ollama et Mailpit, comme avant).
  `npm run build` et `npm run lint` OK après `ab427ff`.
- Étape 8 en direct (backend de la branche sur 5185, Vite 5174, jeux `--seed-manual-test-data` et
  `--seed-manual-writer-applications`, compte `test-003` rendu SuperAdmin le temps des essais puis rétabli) : voir le
  détail de l'étape 8. Données de test laissées : candidature n° 14 acceptée, un rapport et une nuit du 6 décembre pour
  `test-003`.
- Compteur (`02f6508`) : `npm run build` et `npm run lint` OK ; backend inchangé. Vérifié en direct contre Razor sur les
  cinq formulaires (mêmes champs et valeurs, `aria-describedby` lié). Donnée de test ajoutée : article n° 1026 soumis
  par `test-015` (pour afficher le formulaire de revue).

## Prochaine tâche

**Fin de l'étape 8**, sur le backend de la branche (méthode ci-dessus) :

1. Avec les clés Stripe de test (`stripe listen`) : achat depuis `/Credits` et depuis `/app/credits`, retour dans
   l'interface qui a lancé l'achat, crédit ajouté une seule fois.
2. Avec Ollama : synthèse IA admin dans chaque interface, aperçu et téléchargement du PDF (compté dans l'audit).
3. Ensuite : revue de la branche avant la MR vers `developpement`.


## Réanalyse après le pull du 6 décembre 2026

Référence inspectée : `2d36c77`, branche `86-migration-des-pages-manquantes-vers-react`, synchronisée avec sa
référence distante locale et arbre propre avant cette mise à jour. Comparaison avec le `main` local `c493d08` ;
aucun fetch, changement de branche ou push effectué pendant cette réanalyse.

### Constats confirmés dans le code actuel

- Les vues `Views/` et les contrôleurs `Controllers/Mvc/` ne présentent aucune différence avec le `main` local.
- La synthèse React est maintenant `admin/AdminAiReport.tsx`, avec restauration, génération, agrandissement,
  aperçu et téléchargement PDF par API. L’ancien état de travail non commité ne décrit plus le dépôt après pull.
- Le proxy Vite est limité ; `ReactClientHosting` sert le build et les liens directs sous `/app` ; le Dockerfile
  construit React avec Node puis copie le résultat dans l’image ASP.NET. Ces morceaux ne sont plus à refaire.
- La page React introuvable et les compteurs de caractères admin sont présents.
- Les étapes 1 à 7 sont largement implémentées. Les validations visuelles et de parcours listées plus haut sont
  celles du relais précédent, et n’ont pas été rejouées pendant cette réanalyse. La clôture exige encore les
  vérifications de l’étape 8 et les points ci-dessous.

### Points ouverts supplémentaires

1. **Langues indépendantes** : `apiFetch.ts` envoie par défaut les cookies (`same-origin`), alors que `Program.cs`
   donne priorité au cookie Razor sur `Accept-Language`. Les appels de synthèse et de gestion des comptes utilisent
   ce défaut. Une langue Razor différente de React peut donc déterminer les erreurs ou le rapport reçu. Ajouter
   un test de cultures contradictoires et harmoniser les appels JWT sans modifier la langue de Razor.
2. **Synthèse après changement de langue** : l’effet de restauration de `AdminAiReport` dépend de la sélection
   (`key`), pas de `lang`. Vérifier puis corriger l’invalidation du rapport affiché au changement de langue,
   conjointement au point précédent.
3. **Recalcul SuperAdmin** : `POST /Admin/Scores/Recalculate/{userId}` existe uniquement en MVC, sans écran.
   L’exclusion précédente couvre la parité des pages, pas l’exigence de parité de toutes les fonctionnalités.
   Examiner son équivalent API autorisé avant de déclarer la séparation fonctionnelle exhaustive ; ne pas
   inventer une nouvelle page pour cette seule action technique.
4. **Navigation des pages Identity en développement** : le suivi signale des liens de gabarit vers des routes
   Razor non relayées sur Vite. L’exception d’authentification ne dispense pas de vérifier ces retours et liens.
5. **Validation externe** : achat Stripe de test et génération réelle Ollama, puis aperçu/téléchargement PDF et
   audit, restent à exécuter dans les deux interfaces. L’absence de ces services rapportée précédemment concernait
   le poste du relais ; leur disponibilité sur le Mac actuel n’a pas été vérifiée ici.

### Vérifications exécutées sur cette révision

- `npm run build` : réussi. Avertissements non bloquants : chunk principal supérieur à 500 kB et images `/img/fonds/*`
  résolues à l’exécution par le backend.
- `npm run lint` : réussi.
- `dotnet test sleeptracker.Tests --configuration Release --no-restore --filter
  'FullyQualifiedName~InterfaceSeparationTests|FullyQualifiedName~ReactClientHostingTests|FullyQualifiedName~AdminReactLoginTests|FullyQualifiedName~AdminSummaryApiTests'` :
  **41 réussis, 0 échec, 0 ignoré**. Compilation Release incluse. Exécution hors sandbox nécessaire sur ce poste.
- La suite complète (1328 réussis dans le relais précédent), Docker et les essais visuels n’ont pas été réexécutés.

### Prochaine tâche révisée

Corriger et tester d’abord l’indépendance des langues API et l’invalidation de la synthèse au changement de langue,
avec un commit par morceau ; ensuite terminer les essais réels Ollama/Stripe et la revue des points fonctionnels
restants. Cette réanalyse modifie seulement la documentation, pas les interfaces ni les services.

## Correctif suivant — langue des appels API React

Les appels authentifiés JSON et binaires imposent désormais `credentials: omit` : le JWT est conservé, le cookie
Razor ne peut plus remplacer `Accept-Language`. Les écritures suivent la même règle ; Identity/OIDC reste inchangé.
Tests exécutables avec `node --test frontend-react/tests/apiFetch.test.mjs` : 2 réussis (JSON, POST, PDF,
langue explicite et erreurs par champ). Build et lint React réussis ; avertissements de build inchangés.

## Correctif suivant — synthèse lors du changement de langue

Le panneau est recréé à chaque changement de langue : rapport, modale et aperçu précédents sont retirés.
La restauration, la génération et les PDF transmettent explicitement la langue sélectionnée, sans dépendre de
l’ordre des effets React qui mettent à jour `<html lang>`. Les réponses tardives d’une sélection/langue abandonnée
sont ignorées ; les URL temporaires d’aperçu sont libérées au démontage. Aucune génération automatique ajoutée.

Les points ouverts 1 et 2 de la réanalyse sont corrigés dans le code. Tests :
`node --test frontend-react/tests/apiFetch.test.mjs` (3 réussis, dont synthèse/restauration/PDF FR/EN/ES,
langue HTML différente, paramètres numériques et distinction aperçu/téléchargement). Build et lint React réussis.
Audit/polish impeccable limité au code et aux états asynchrones ; aucun changement de style ou de texte.
Accès navigateur indisponible dans ce chat : changement de langue avec une modale ouverte, clavier et rendu
clair/sombre à 375/1280 px restent à vérifier en direct. Ces tests ne remplacent pas l’essai Ollama réel.

Prochaine tâche : essais réels Ollama et Stripe, puis revue des points 3 et 4 (recalcul SuperAdmin et liens Identity).
Les corrections sont en commits locaux, aucun push effectué.

## Navigation depuis les pages Identity partagées

Les liens du header/footer Identity reconnaissent un retour React local ou un contexte OIDC validé pour le client
React. Logo, articles, matériel et confidentialité restent sous `/app/` ; les pages Razor ordinaires conservent
leurs liens. Connexion/inscription/mot de passe oublié conservent le contexte de retour. Aucun élargissement du proxy.
Tests HTTP réels : 44 réussis (AdminReactLoginTests, InterfaceSeparationTests, PasswordReset), avec parcours OIDC,
liens des trois pages partagées et rejet d’un retour externe pour la sélection de l’interface. Pas de refonte visuelle.

## Accueil public après déconnexion React

`post_logout_redirect_uri` vise maintenant `/app/home`, autorisé explicitement dans IdentityServer. L’ancien retour
`/app/` reste accepté pour les onglets déjà ouverts. Sans session, l’entrée `/app/` affiche l’accueil React au lieu
de déclencher une connexion ; avec une session existante, le tableau de bord reprend son échange OIDC. Un accès
explicite à `/app/tracking` ou aux autres pages membres reste protégé.

Validation : 52 tests backend réussis (AuthTests, AdminReactLoginTests, InterfaceSeparationTests), dont les deux
retours de déconnexion et les liens publics de sa confirmation ; 7 tests Node réussis (API et démarrage réel du
module React avec frontières OIDC/React simulées) ; build et lint React réussis. Accès navigateur indisponible :
parcours visuel non rejoué. Redémarrer le backend pour charger les nouvelles URI de déconnexion et les vues Identity.

## Inscription — contexte après validation et instance locale

Le formulaire d’inscription conserve explicitement `ReturnUrl` dans son action POST ; la navigation Identity sait
également le lire dans le champ caché d’un formulaire soumis sans query string. Un formulaire invalide garde donc
les sorties React. Validation : 33 tests réussis (AdminReactLoginTests et CriticalFlowsTests, versions Razor incluses).
Le backend local 5175 servait encore une ancienne compilation Debug : relancé avec le code courant. Vérification
HTTP réelle sur 5175 et via Vite 5173 : logo `/app/home`, articles `/app/articles`, matériel `/app/equipment`,
confidentialité `/app/privacy` et action du formulaire avec retour `/app/`. Aucun compte créé dans la BD locale
pour ce contrôle (les inscriptions automatisées utilisent la base de test).

## Retour de génération des rapports client React

Le statut de génération (demande, attente, prêt et échec) et les erreurs de soumission sont regroupés sous le bouton
« Générer le rapport », centrés et sans bandeau vert au-dessus des colonnes. Une zone réservée, dimensionnée par
le texte d’attente traduit, stabilise la carte sans hauteur fixe ni texte tronqué. Les statuts restent annoncés
via aria-live et le bouton décrit cette zone. Messages de courriel/PDF inchangés, services métier inchangés.
Revue de code selon impeccable (états, thèmes/tokens, textes FR/EN/ES) ; build et lint React réussis. Vérification
visuelle en navigateur non effectuée dans ce chat ; à vérifier en clair/sombre et mobile lors du prochain essai.

## Bouton pendant la génération asynchrone

Le bouton client est maintenant grisé, désactivé et libellé « En cours de génération… » pendant l’envoi puis tant
qu’une demande/rapport est en attente. Le badge de coût est masqué pendant cet état. Le retour de succès indique
simplement « Votre rapport est prêt. » (FR/EN/ES), sans « Chargement… ». Les mises à jour SignalR et le sondage
existants réactivent le bouton au rafraîchissement de l’état final. Build/lint réussis ; pas d’essai visuel réalisé.

## Confirmations discrètes après saisie des scores

Dans les pages React Sommeil et Habitudes, les confirmations d’enregistrement/modification (y compris « comme hier »)
s’affichent sous les boutons du formulaire dans une zone réservée, sans bandeau vert en haut ni modale bloquante.
Textes traduits et annonces aria-live conservés. Les erreurs de validation et retours de suppression restent inchangés.
Revue de code des états et tokens selon impeccable ; build/lint réussis. Rendu visuel non vérifié dans ce chat.

Confirmation visuelle demandée ensuite : texte de succès en vert via `--bs-success-text-emphasis`, adapté aux thèmes Bootstrap clair/sombre ; position et espacement conservés.

## Retours de suppression discrets

Les confirmations de suppression des nuits/journées React sont maintenant placées dans la carte Historique,
en texte ambre (`--bs-warning-text-emphasis`) et sans bandeau global. Les échecs de suppression restent au même
endroit mais en rouge (`--bs-danger-text-emphasis`). Zone réservée, textes FR/EN/ES et annonces aria-live conservés ;
la modale de confirmation préalable reste inchangée. Build/lint réussis, rendu visuel non vérifié dans ce chat.

## Date et disparition des confirmations

Les suppressions indiquent maintenant la date localisée (« La nuit/la journée du … a été supprimée. »), en rouge
via le token danger adapté aux thèmes. Les confirmations de saisie et suppression disparaissent après cinq secondes ;
le délai est renouvelé pour chaque nouveau message et nettoyé au démontage. Les erreurs restent visibles.
Traductions FR/EN/ES ajoutées ; build/lint réussis, rendu et délai en navigateur non vérifiés dans ce chat.

## Confirmations admin temporaires et fondu

Composant commun `AdminNotice` pour les confirmations React des articles, matériel, comptes/rôles, candidatures et
synthèse IA. Texte discret sans fond de bandeau ; succès vert, suppression/refus rouge, dépublication et changements
sensibles ambre. Après cinq secondes, fondu anime.js v4 de 220 ms ; disparition immédiate avec réduction des animations.
Le composant réserve sa place, nettoie délais/animation au démontage et renouvelle le délai à la nouvelle confirmation.
Les erreurs et états en cours ne sont pas masqués automatiquement ; les statuts de compte/candidature restent dans
les données affichées. Build et lint réussis. Vérification du rendu et du fondu en navigateur restant à faire.

## Même fondu côté utilisateur

Le mécanisme `TimedNotice` est partagé entre l’admin et les confirmations Sommeil/Habitudes : cinq secondes puis
fondu de 220 ms, sans déplacement, avec disparition sans animation en mode réduction des mouvements. Vert pour
l’enregistrement et rouge pour la suppression conservés. Les erreurs restent persistantes. Les anciens délais de
masquage immédiat sont retirés pour ne pas couper le fondu. Build/lint réussis ; effet non vérifié en navigateur ici.

Ajustement demandé : fondu partagé ralenti à 400 ms (délai avant disparition toujours 5 secondes), avec délai de secours à 500 ms pour ne pas couper l’animation.

## Compteurs admin filtrés par période

Les trois cartes (comptes inscrits, rapports générés, crédits vendus) sont déplacées après le formulaire de période
et utilisent `observedMetrics.current` de l’API statistiques, y compris sans comparaison. Aucun calcul métier ajouté
au client. Dates UTC affichées dans les cartes, indication de période incomplète, chiffres masqués pendant le
chargement ; les droits de visibilité suivent `access`. Accès rapides inchangés (files actuelles).
Les totaux globaux de l’API overview restent disponibles, mais ne servent plus à ces cartes React.
Validation : 11 tests AdminOverviewApiTests réussis, build/lint React réussis. Rendu visuel non vérifié ici.

## Périodes rapides admin

Ajout de boutons Aujourd’hui, 7 derniers jours, 30 derniers jours et Cette année au-dessus des dates/cartes.
Bornes inclusives UTC (les 7/30 jours incluent aujourd’hui), année du 1er janvier à aujourd’hui. Le bouton actif
suit les dates affichées ; sélection manuelle, regroupement et comparaison conservés. Textes FR/EN/ES.
Deux tests de dates réussis (passage d’année, UTC et année bissextile), build/lint réussis. Rendu non vérifié ici.
