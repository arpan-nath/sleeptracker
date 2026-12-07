# Mon compte : profil, mot de passe, mes données

Pages Identity « Manage » surchargées (cahier des charges 4.A et 8, issue #32), sous `/Identity/Account/Manage`. On y arrive par le menu du compte, « Mon profil », dans le header.

| Page | Chemin | Contenu |
|---|---|---|
| Profil | `/Identity/Account/Manage` | Date de naissance, fuseau horaire, objectif d'heures par nuit, objectif personnel, langue préférée. L'adresse courriel est affichée, pas modifiable. |
| Mot de passe | `/Identity/Account/Manage/ChangePassword` | Changement du mot de passe : la page Identity, stylée et traduite. |
| Double authentification | `/Identity/Account/Manage/TwoFactorAuthentication` | État, activation par une application d'authentification, codes de récupération, désactivation (issue #50). |
| Mes données | `/Identity/Account/Manage/PersonalData` | Export JSON et suppression du compte. |

Code :
- `Services/Account/AccountService.cs` porte le profil, l'export et la suppression ;
- les pages sont dans `Areas/Identity/Pages/Account/Manage/` ;
- les styles sont dans `wwwroot/css/pages/account.css`, avec les champs de `auth.css`.

## Profil

- **Règles** : les mêmes qu'à l'inscription. Date de naissance passée, fuseau de la liste, objectif de 4 à 12 h par demi-heure, objectif personnel obligatoire (500 caractères au plus), langue FR, EN ou ES. Les erreurs s'affichent sous chaque champ (422).
- **Objectif d'heures** : le changer recalcule tous les Scores de Sommeil de l'utilisateur (`ISleepScoreService.RecalculateAllAsync`), car la durée est notée par rapport à cet objectif.
- **Fuseau horaire** : il fixe « aujourd'hui » pour le suivi (`IUserClock`), qui le lit à chaque requête.
- **Langue préférée** : elle est enregistrée dans `UserPreference.PreferredLanguage` et appliquée tout de suite, avec le même cookie de culture que le sélecteur du header.
- **Téléphone** : retiré. Il n'existe pas dans le modèle du cahier des charges.

## Mes données

**Export** (`ExportAsync`) : un fichier JSON avec toutes les données de l'utilisateur, et seulement les siennes :
- compte, préférences ;
- nuits (notes comprises), habitudes, scores avec leur détail ;
- expérience personnelle en cours ou la dernière (évolution #56) ;
- rapports terminés, avec chiffres et recommandations ;
- transactions de crédits, commandes ;
- commentaires et mentions « j'aime ».

Chaque export est inscrit dans `AuditLog` (`ExportUserData`).

**Suppression** (`DeleteAsync`), après saisie du mot de passe et une case à cocher :

| Données | Sort |
|---|---|
| Compte, préférences, nuits, habitudes, scores, expérience personnelle, rapports, commentaires, « j'aime », rôles et données Identity | Supprimés (cascade) |
| PDF des rapports | Fichiers supprimés |
| `Order`, `CreditTransaction` | Gardés pour la comptabilité, `UserId` mis à null |
| `AuditLog` (auteur ou utilisateur visé) | Gardés, `PerformedByUserId` et `AffectedUserId` mis à null avant la suppression |

Une ligne d'audit `DeleteAccount`, sans lien vers la personne, garde la trace de la suppression. L'utilisateur est ensuite déconnecté et renvoyé à l'accueil, avec un message.

**Compte auteur d'articles** : `Article.AuthorUserId` est en suppression restreinte et le cahier des charges ne dit pas quoi faire de ces articles. Le compte n'est donc pas supprimé, avec un message qui renvoie vers un administrateur. C'est une décision d'équipe à prendre avec la gestion des articles (#38 et suivantes). Le compte de démonstration est dans ce cas, puisqu'il écrit les articles de démonstration.

## Double authentification (issue #50)

Le cahier des charges 4.A demande la « 2FA lorsque demandé » : chaque utilisateur peut l'activer depuis « Mon compte ». Elle passe par une application d'authentification (TOTP, 6 chiffres) ; la 2FA par SMS est hors périmètre.

1. **Activation** (`EnableAuthenticator`) :
   - la page montre un QR code et la clé, groupée par quatre caractères pour une saisie à la main ;
   - le QR code est généré côté serveur en SVG (QRCoder, licence MIT), donc sans JavaScript, et reste noir sur blanc pour être lisible par les applications ;
   - la 2FA n'est activée qu'après la vérification d'un premier code.
2. **Codes de récupération** :
   - 10 codes sont créés à la première activation et affichés une seule fois (`ShowRecoveryCodes`, via TempData) ;
   - chacun ne sert qu'une fois ;
   - l'état indique le nombre restant et alerte à partir de 3 ;
   - on peut en générer de nouveaux, qui remplacent les anciens.
3. **Connexion** : après le mot de passe, `LoginWith2fa` demande le code de l'application. Une case « Ne plus demander sur cet appareil » est proposée. `LoginWithRecoveryCode` sert en cas de téléphone perdu. Les codes invalides comptent pour le verrouillage du compte, comme les mots de passe.
4. **Désactivation et nouvelle clé** : ce sont des actions de la page `TwoFactorAuthentication`. Une nouvelle clé désactive la 2FA jusqu'à ce que l'application soit reconfigurée.

## Mot de passe oublié (issue #64)

1. **Demande** : le lien « Mot de passe oublié ? » de la connexion mène à `ForgotPassword`. La page répond toujours « Vérifiez votre boîte de réception », que l'adresse corresponde à un compte ou non. L'envoi se fait en arrière-plan (`IBackgroundTaskQueue`), donc le délai de réponse ne trahit pas non plus l'existence du compte.
2. **Courriel** : `PasswordResetMailer` (`Services/Identity/PasswordReset.cs`) envoie le lien par MailKit, dans la langue de la demande. Seul un compte **actif** reçoit un courriel : rien n'est envoyé à un compte suspendu, désactivé ou inexistant.
3. **Lien** : `/Identity/Account/ResetPassword?code=…`. Il est construit à partir de `PasswordReset:PublicBaseUrl`, jamais à partir de l'en-tête `Host` de la requête, qu'un attaquant pourrait choisir pour détourner le lien. En développement seulement, sans cette clé, l'adresse de la requête sert de repli. Hors développement, sans cette clé, aucun lien n'est envoyé et un avertissement est journalisé.
   Demandé depuis React (retour `/app/…`), le lien garde ce retour (`&returnUrl=%2Fapp%2F…`, issue #91) : la page de réinitialisation, sa confirmation et la connexion restent dans React, puis ramènent à l'écran d'origine. Le retour n'est gardé que si le lien s'ouvre sur une origine qui sert React, c'est-à-dire listée dans `IdentityServer:ReactOrigins` (hors développement, l'adresse publique y figure quand l'app sert React). En développement seulement, une adresse locale qui ne sert pas React (par exemple `PublicBaseUrl` sur le backend) est remplacée par l'origine de Vite (en-tête `Origin`) si elle est autorisée et en HTTPS ou sur la machine locale (le jeton ne circule jamais en clair sur le réseau). Sinon, le lien garde son adresse, sans retour React : une adresse publique (un tunnel) reste joignable depuis un autre appareil. `/app` devient `/app/`. Seul un chemin qui reste sous `/app` est repris (pas de `.`, `..` ni `\`, même encodés) ; un retour OpenID Connect (`/connect/…`), qui expire, devient l'accueil React `/app/`. Depuis Razor, le lien n'a pas de retour.
4. **Nouveau mot de passe** : la page demande l'adresse du compte et le nouveau mot de passe, avec les règles de l'inscription. Un lien absent, illisible, expiré ou déjà utilisé donne un seul message, « Ce lien n'est pas valide ou a expiré », avec un bouton pour en demander un nouveau. Après le changement, le jeton de sécurité est renouvelé, ce qui ferme les sessions ouvertes et rend le lien inutilisable, et un verrouillage dû à trop d'essais est levé.
5. **Limite** : par adresse IP, `MaxRequestsPerWindow` demandes par `WindowMinutes` (5 par 15 minutes par défaut). Au-delà, retour au formulaire avec « Trop de demandes depuis cette connexion » (code 429).

| Clé (`PasswordReset:…`) | Défaut | Rôle |
|---|---|---|
| `PublicBaseUrl` | *(vide)* | Adresse publique de l'app, base du lien (ex. `https://sleeptrack.example`). Obligatoire hors développement. |
| `LinkLifetimeMinutes` | `120` | Validité du lien (`DataProtectionTokenProviderOptions.TokenLifespan`). |
| `MaxRequestsPerWindow` / `WindowMinutes` | `5` / `15` | Limite des demandes par adresse IP. |

## Pages d'erreur (issue #64)

Une réponse d'erreur sans contenu d'une page de l'app (404, 400 de l'antiforgery…) est réexécutée vers `/Home/StatusCode` (`UseStatusCodePagesWithReExecute`). La page garde le code d'origine (lu dans `IStatusCodeReExecuteFeature`, jamais dans la requête) et reprend le style des pages de compte. `/api` garde ses réponses ProblemDetails ; le hub (`/hubs`) et les points OpenID Connect (`/connect`, `/.well-known`) gardent leurs propres réponses. Hors développement, une exception affiche `Views/Shared/Error.cshtml` : un message pour l'utilisateur et un code de référence, sans aucun détail technique.

## Pages Identity non proposées

Ces pages de l'UI Identity par défaut répondent 404 (`Services/Identity/HiddenAccountPages.cs`) :
- le changement de courriel (hors périmètre de la #32) ;
- les pages 2FA par défaut `Disable2fa`, `ResetAuthenticator` et `GenerateRecoveryCodes`, remplacées par les actions de la page « Double authentification » ;
- les connexions externes et `SetPassword` ;
- les anciennes pages d'export et de suppression, remplacées par « Mes données ».

## Tests

- `sleeptracker.Tests/Account/AccountServiceTests.cs` couvre :
  - la suppression d'un compte qui a des nuits, des habitudes, des transactions, des commandes, des journaux d'audit, des rapports, des commentaires et des « j'aime » ;
  - l'auteur d'articles, qui n'est pas supprimé ;
  - l'export limité à l'utilisateur ;
  - la validation du profil et le recalcul des scores.
- `sleeptracker.Tests/Integration/AccountPagesTests.cs`, par l'app complète, couvre :
  - les pages non proposées en 404 ;
  - un nouvel objectif qui change le score et un nouveau fuseau qui change le jour du suivi ;
  - les erreurs traduites en 422 ;
  - l'export ;
  - la suppression confirmée par le mot de passe, puis la déconnexion et la connexion refusée.
- `sleeptracker.Tests/Integration/TwoFactorTests.cs` couvre la 2FA avec de vrais codes TOTP (RFC 6238) :
  - l'activation, et le refus d'un code invalide ;
  - la connexion qui demande le code puis l'accepte ;
  - un code de récupération qui ne sert qu'une fois ;
  - la désactivation ;
  - les pages de code inaccessibles sans mot de passe valide.
- `sleeptracker.Tests/Integration/PasswordResetTests.cs` couvre le mot de passe oublié, avec un expéditeur de test qui garde les courriels :
  - le parcours complet : demande, courriel, lien, nouveau mot de passe, connexion avec le nouveau et refus de l'ancien ;
  - un lien déjà utilisé, illisible ou associé à une autre adresse, et une page sans lien ;
  - la même réponse, sans courriel, pour une adresse inconnue ou un compte suspendu ;
  - un lien qui ne reprend jamais l'en-tête `Host` de la requête ;
  - la limite de demandes par adresse IP.
- `sleeptracker.Tests/Integration/StatusPagesTests.cs` couvre les pages 404 de l'app (adresse inconnue, page Identity masquée), les réponses ProblemDetails gardées sur `/api` et la page d'erreur sans texte de développement.
