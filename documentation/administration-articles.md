# Administration des articles — issue #38

## Service et contrats

`IAdminArticleService` est enregistré dans l’injection de dépendances. Il expose la liste administrative (brouillons compris), le détail par identifiant, les types existants, la sauvegarde, la publication/dépublication et la suppression.

`SaveArticleCommand` contient les champs éditables de l’issue ; `SaveResult<ArticleSaveStatus>` fournit un statut et des erreurs de champ réutilisables par Razor ou une API. L’identité de l’auteur doit venir de la session du contrôleur, jamais du formulaire. Une modification conserve l’auteur existant, `PublishedAt` et `IsFeatured`.

- Un nouvel article est toujours un brouillon. Publier fixe `PublishedAt` à l’heure UTC du `TimeProvider`. Publier à nouveau un article déjà publié conserve sa date ; dépublier remet la date à null.
- Un slug vide est généré depuis le titre (minuscules, accents retirés, tirets, maximum 200 caractères). Un slug fourni est normalisé en minuscules puis validé. Les doublons renvoient une erreur sur `Slug` ; l’index unique SQL Server protège aussi les créations simultanées.
- Le corps accepte le texte brut du parseur public : paragraphes, lignes `## Titre` et listes `- élément`. Les balises HTML sont refusées ; le rendu public conserve son encodage Razor.
- Une couverture est facultative. Seules les URL absolues HTTP(S), sans identifiants, sont acceptées. Le serveur ne télécharge pas l’image.
- Les tags sont normalisés en minuscules, dédupliqués, réutilisés ou créés à la sauvegarde. L’article et ses liaisons sont enregistrés en une seule sauvegarde EF atomique. Un conflit SQL Server de création d’un tag renvoie `Conflict` pour permettre une nouvelle tentative.
- La suppression conserve les tags et types de référence. Les liaisons, commentaires et mentions J’aime suivent les cascades du modèle existant.

## Validation

Tests SQLite : création en brouillon, exclusion du public, publication/dépublication, conservation de l’auteur et de la date, remplacement des tags, refus des doublons sur création/modification, URL invalides, HTML, longueurs, type inconnu, suppression et annulation.

Les courses entre écritures SQL Server ne sont pas simulées par ces tests SQLite.

## Interface et accès

La politique `AdminArticleAccess` réserve la gestion à `SuperAdmin` et `AdminArticle`. Le lien « Gérer les articles » du layout admin suit la même politique. Les autres rôles ne peuvent pas accéder directement aux actions.

| Route sous `/Admin/Articles` | Méthodes | Comportement |
|---|---|---|
| Racine | GET | Liste des articles, brouillons compris |
| `/new` | GET / POST | Formulaire et création en brouillon |
| `/{id}/edit` | GET / POST | Formulaire prérempli et sauvegarde |
| `/{id}/publish` | POST | Publication |
| `/{id}/unpublish` | POST | Dépublication |
| `/{id}/delete` | GET / POST | Confirmation puis suppression |

Toutes les écritures exigent un jeton antiforgery. Les champs auteur, date de publication et mise en avant ne sont pas liés au formulaire. Les identifiants inconnus renvoient 404. Une entrée invalide renvoie 400 ; un slug déjà utilisé ou un conflit de sauvegarde renvoie 409, avec conservation de la saisie et erreurs localisées liées aux champs.

La liste, l’éditeur et la confirmation utilisent le layout et les tokens admin existants, en français, anglais et espagnol. Modifier un article publié met immédiatement son contenu public à jour ; le formulaire l’indique. La confirmation explique la suppression définitive des commentaires et des mentions J’aime. Aucun changement de schéma ni migration n’est nécessaire.

## Vérifications complémentaires

Les tests HTTP couvrent les rôles, l’accès anonyme, l’antiforgery, le cycle complet de gestion, le refus des champs forgés, les doublons en FR/EN/ES et les entrées invalides. La suite complète compte 544 tests réussis et un test Mailpit ignoré lors de la validation de cette issue.

Les trois écrans ont été capturés en FR/EN/ES, en clair/sombre et à 375/1280 px : aucun débordement horizontal et un seul titre principal par page. Ces vérifications ne remplacent pas un audit complet avec lecteur d’écran. Les captures de travail sont conservées sous `.impeccable/review/admin-articles/` et ne font pas partie du produit.

Revue Impeccable du 28 novembre 2026 : verdict indépendant `ship` sur les 36 captures de la matrice, l’édition préremplie et les erreurs du formulaire. Les données affichées proviennent du seed existant en environnement Development. Le formulaire vide expose quatre champs invalides, tous les liens `aria-describedby` pointent vers un élément présent et le passage au clavier du titre au slug conserve un focus visible. La revue documentaire confirme l’utilisation du système partagé sans changement des tokens. Aucun problème matériel ni nouvelle suppression de règle n’a été relevé dans ce périmètre ; les écarts préexistants des templates statiques restent hors de cette issue.

## Extension #42 — articles des rédacteurs

Les articles issus de `/Writer/Articles` passent par un examen distinct. Leur contenu ne se modifie pas depuis le formulaire admin ; la publication directe est refusée côté serveur. La liste propose l'examen, qui publie la version soumise ou la refuse avec une raison. La dépublication renvoie au brouillon et impose une nouvelle soumission. Les propres articles admin conservent le comportement décrit plus haut. Voir [articles-redacteurs.md](articles-redacteurs.md) pour les états, les droits, la protection des décisions périmées et les migrations.
