# Administration des utilisateurs — #40

## Parcours et droits

`/Admin/Users` propose une recherche partielle par courriel (insensible à la casse via le courriel normalisé), 20 comptes par page et un accès à leur fiche. La fiche affiche courriel, statut et rôles ; elle permet les seules actions autorisées. Une page de confirmation précède la suspension. Aucun compte n’est supprimé depuis l’administration.

Répartition validée par David le 28 novembre 2026 :

| Acteur | Statut des comptes | Rôles modifiables |
|---|---|---|
| AdminUtilisateur | Comptes sans rôle administratif | Aucun rôle administratif ; aucun changement de rôle dans cette version |
| GestionnaireAdministrateur | Comptes ordinaires et administrateurs spécialisés | AdminUtilisateur, AdminMateriel, AdminArticle |
| SuperAdmin | Tous les autres comptes actifs ou suspendus | Rôles existants, sauf son propre rôle SuperAdmin |

Les trois rôles peuvent consulter la liste et les fiches. Un gestionnaire ne peut pas modifier un SuperAdmin ni un autre gestionnaire. Un administrateur ne peut pas se suspendre lui-même. Un compte `Deactivated` ne peut pas être réactivé par ce parcours : ce statut reste distinct de `Suspended`. Aucun nouveau rôle n’est créé ici ; le parcours rédacteur reste dans ses issues dédiées.

## Service et audit

Le contrôleur appelle `IAdminUserService`, avec des DTO indépendants des vues. L’identité de l’auteur vient de la session. Les permissions de l’auteur et de la cible sont relues en base dans une transaction sérialisable avant toute mutation ; les champs envoyés par le navigateur ne constituent jamais une autorisation.

Le changement et sa ligne `AuditLog` sont sauvegardés dans la même transaction. Le journal contient l’auteur, la cible, la date UTC, l’action et un détail JSON (ancien/nouveau statut ou rôle ajouté/retiré). Une demande refusée ou sans changement ne crée pas de faux événement de modification. Les actions utilisent `ChangeUserStatus`, `AssignAdminRole` et `ChangeAdminRole`, déjà présents dans le modèle.

Un conflit de concurrence EF laisse l’état précédent intact et invite l’administrateur à relire la fiche. Aucun changement de schéma ni migration n’est nécessaire.

## Routes et protection

| Route | Méthode | Fonction |
|---|---|---|
| `/Admin/Users?search=...&page=...` | GET | Recherche et pagination |
| `/Admin/Users/{id}` | GET | Fiche utilisateur |
| `/Admin/Users/{id}/suspend` | GET | Confirmation, sans modification |
| `/Admin/Users/{id}/status` | POST | Suspension ou réactivation |
| `/Admin/Users/{id}/role` | POST | Attribution ou retrait d’un rôle |

Les POST exigent un jeton antiforgery ; les valeurs booléennes absentes ou invalides sont refusées. Une cible inconnue renvoie 404. Les actions interdites utilisent le mécanisme Identity d’accès refusé. Les changements réussis reviennent à la fiche avec un résultat localisé.

## Sessions et suspension

- Le statut actif est exigé à la connexion et lors de la validation du code 2FA ou de récupération. Une suspension entre les deux facteurs ne permet pas d’ouvrir une session.
- Toute modification de statut ou de rôle renouvelle le `SecurityStamp`. Le cookie Identity est vérifié à chaque requête : les anciennes sessions navigateur doivent se reconnecter. Cela ajoute des lectures Identity en base par requête, choix explicite pour appliquer immédiatement les changements administratifs.
- Un contrôle de statut protège les sessions authentifiées ; les politiques API/MCP/hub contrôlent également les comptes associés aux jetons déjà émis. Les jetons machine sans utilisateur ne représentent pas un compte à suspendre.
- Les JWT ne sont pas supprimés cryptographiquement : leur utilisation est refusée tant que le compte n’est pas actif. Une réactivation peut donc permettre de réutiliser un JWT encore valide. La révocation des rôles concerne les cookies d’administration ; aucun endpoint admin JWT n’est ajouté.
- Un flux SignalR déjà établi n’est pas fermé activement par cette issue ; le contrôle intervient à une nouvelle autorisation/connexion. Aucun appel réseau déjà en cours n’est annulé rétroactivement.
- La configuration de l’authentificateur rafraîchit la session courante lorsque sa clé ou son activation change le `SecurityStamp`, pour éviter de déconnecter l’utilisateur au milieu du parcours 2FA.

## Validation

Tests service : règles de hiérarchie, refus d’élévation et d’auto-suspension, protection du propre rôle SuperAdmin, acteur suspendu, statut désactivé, audit des mutations, absence d’audit sur refus ou répétition, recherche, pagination et identifiants inconnus.

Tests HTTP avec vrais cookies Identity : accès et navigation des six rôles, antiforgery, anonymes, suspension/réactivation, refus API avec compte suspendu et révocation d’une session après retrait d’un rôle. Un test 2FA couvre la suspension entre les deux facteurs, sans consommation d’un code de récupération. Les scénarios 2FA existants continuent à passer.

Contrôles visuels : liste, fiche et confirmation en FR/EN/ES, clair/sombre, 375/1280 px (36 captures) ; recherche vide à 375/1280 px ; focus visible entre champ et bouton de recherche. Aucun débordement horizontal ni titre principal multiple dans la matrice. Captures de travail sous `.impeccable/review/admin-users/`, avec les comptes de démonstration locaux existants. Aucun compte réel modifié pendant la revue navigateur.

Validation finale : build Release sans avertissement ni erreur ; 669 tests réussis et 2 tests Mailpit ignorés. Revue Impeccable indépendante : `ship` sur les 38 captures, aucun problème matériel ni nouvelle règle ignorée. Revue documentaire : tokens et 43 clés UI pertinentes vérifiés ; absence de DESIGN.md préservée pour cette extension ordinaire.
