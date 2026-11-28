# Mon compte : profil, mot de passe, mes données

Pages Identity « Manage » surchargées (cahier des charges 4.A et 8, issue #32), sous `/Identity/Account/Manage`. On y arrive par le menu du compte, « Mon profil », dans le header.

| Page | Chemin | Contenu |
|---|---|---|
| Profil | `/Identity/Account/Manage` | Date de naissance, fuseau horaire, objectif d'heures par nuit, objectif personnel, langue préférée. L'adresse courriel est affichée, pas modifiable. |
| Mot de passe | `/Identity/Account/Manage/ChangePassword` | Changement du mot de passe : la page Identity, stylée et traduite. |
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
- rapports terminés, avec chiffres et recommandations ;
- transactions de crédits, commandes ;
- commentaires et mentions « j'aime ».

Chaque export est inscrit dans `AuditLog` (`ExportUserData`).

**Suppression** (`DeleteAsync`), après saisie du mot de passe et une case à cocher :

| Données | Sort |
|---|---|
| Compte, préférences, nuits, habitudes, scores, rapports, commentaires, « j'aime », rôles et données Identity | Supprimés (cascade) |
| PDF des rapports | Fichiers supprimés |
| `Order`, `CreditTransaction` | Gardés pour la comptabilité, `UserId` mis à null |
| `AuditLog` (auteur ou utilisateur visé) | Gardés, `PerformedByUserId` et `AffectedUserId` mis à null avant la suppression |

Une ligne d'audit `DeleteAccount`, sans lien vers la personne, garde la trace de la suppression. L'utilisateur est ensuite déconnecté et renvoyé à l'accueil, avec un message.

**Compte auteur d'articles** : `Article.AuthorUserId` est en suppression restreinte et le cahier des charges ne dit pas quoi faire de ces articles. Le compte n'est donc pas supprimé, avec un message qui renvoie vers un administrateur. C'est une décision d'équipe à prendre avec la gestion des articles (#38 et suivantes). Le compte de démonstration est dans ce cas, puisqu'il écrit les articles de démonstration.

## Pages Identity non proposées

Ces pages de l'UI Identity par défaut répondent 404 (`Services/Identity/HiddenAccountPages.cs`) :
- le changement de courriel (hors périmètre de la #32) ;
- la double authentification, qui reviendra avec l'issue #50 ;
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
