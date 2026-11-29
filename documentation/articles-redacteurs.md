# Soumission et confirmation des articles (#42)

## Parcours validé

L'espace `/Writer/Articles` est réservé au rôle `Redacteur`. Le menu du compte propose « Mes articles ». L'auteur crée et modifie ses propres brouillons, les consulte puis les soumet. Un article soumis ou publié est verrouillé côté auteur. Après refus, le motif est visible ; l'auteur peut corriger le contenu et le soumettre à nouveau. Enregistrer une correction ne publie rien et conserve le motif jusqu'à la prochaine soumission.

Depuis `/Admin/Articles`, `AdminArticle` et `SuperAdmin` disposent de l'action « Examiner l'article ». Ils peuvent publier une soumission ou la refuser avec une raison de 1 à 2000 caractères. Un auteur possédant également un rôle administratif ne peut pas approuver sa propre soumission.

Les propres articles créés dans l'espace admin conservent le fonctionnement de #38. Leur politique définitive reste une décision de #51. Les articles créés dans l'espace rédacteur sont marqués `RequiresReview` à la création ; ce marqueur interne empêche un changement de rôle ultérieur ou une requête forgée de contourner l'examen.

## États et données

| État | Action auteur | Action examinateur | Visible publiquement |
|---|---|---|---|
| `Draft` | Modifier, soumettre | Consulter | Non |
| `Submitted` | Consulter | Approuver et publier, refuser | Non |
| `Rejected` | Lire le motif, modifier, resoumettre | Consulter | Non |
| `Published` | Consulter | Dépublier | Oui, lorsque PublishedAt est passé |

La dépublication administrative remet en brouillon. Pour un article de rédacteur, une nouvelle soumission et un nouvel examen sont nécessaires avant republication. Les articles administratifs programmés dans le futur conservent leur date et leur libellé « Publication prévue ».

Le modèle ajoute `Status`, `RejectionReason`, `RequiresReview` et `SubmissionToken`. Ce dernier est renouvelé à chaque soumission et envoyé par le formulaire de décision. L'UPDATE compare la version reçue à celle en base : un formulaire ancien ne peut pas publier un article refusé puis corrigé et resoumis entre-temps. Un conflit renvoie 409 et demande un nouvel examen. Le jeton ne remplace ni l'autorisation ni l'antiforgery.

Les mutations vérifient en base le rôle et le statut actif de l'acteur. Les écritures rédacteur et décisions utilisent des transactions sérialisables ; les transitions sont des UPDATE conditionnels. Les sauvegardes vérifient la propriété et l'état. La validation existante du corps, slug, tags et couverture est partagée avec l'éditeur admin. Les champs auteur, statut, date et obligation d'examen ne sont jamais liés au formulaire d'édition. Les lectures publiques exigent `Status == Published` et une date de publication passée.

## Routes

| Route | Méthode | Usage |
|---|---|---|
| `/Writer/Articles` | GET | Liste personnelle |
| `/Writer/Articles/new` | GET, POST | Créer un brouillon |
| `/Writer/Articles/{id}` | GET | Consulter son article et son état |
| `/Writer/Articles/{id}/edit` | GET, POST | Modifier un brouillon ou un refus |
| `/Writer/Articles/{id}/submit` | POST | Soumettre à examen |
| `/Admin/Articles/{id}/review` | GET, POST | Consulter et rendre une décision sur la version affichée |

Toutes les écritures MVC exigent l'antiforgery. Les pages privées utilisent `no-store`. Les textes passent par les ressources FR/EN/ES. Les champs de l'éditeur sont partagés dans `_ArticleFields`, et le contenu à examiner dans `_ArticleReviewContent` ; aucun nouveau token ni dépendance JS n'est ajouté.

## Déploiement et vérification

Migrations : `StatutsArticlesRedacteurs` puis `VersionSoumissionArticles`. La première reprend l'état des articles existants depuis `PublishedAt` : null devient Draft, une date devient Published (le filtre de date continue d'exclure le futur). Le marqueur `RequiresReview` est faux pour ces articles administratifs existants.

Depuis `backend-dotnet/sleeptracker` :

```bash
dotnet ef database update --project sleeptracker
dotnet test --configuration Release
```

Les tests couvrent propriété, rôles, compte suspendu et rôle retiré, refus motivé, resoumission, verrouillage, publication publique, dépublication, ancien formulaire de décision, champs forgés, antiforgery et parcours HTTP FR/EN/ES. Ils s'exécutent avec SQLite ; ils ne simulent pas deux transactions simultanées SQL Server.

## Bilan de vérification du 29 novembre 2026

Compilation Release réussie. Suite complète : **706 tests réussis, 2 tests Mailpit ignorés**. Les deux migrations ont été appliquées au SQL Server local. Revue indépendante : les quatre findings (décision périmée, publication future, nom accessible, accord du statut refusé) sont corrigés. Revue documentaire conforme au système existant, sans nouveau DESIGN.md ni raster livré. Aucun ignore de règle ajouté.

Captures de travail sous `.impeccable/review/writer-articles/` : liste et éditeur français ; examen administratif en FR/EN/ES, à 375 et 1280 px, avec captures claires et sombres selon les écrans ; formulaire incomplet et refus sans motif examinés. La matrice complète langue × thème × largeur × écran, les contrastes calculés et le parcours clavier complet restent à terminer. La capture `review-actions-es-light-375.png` ne montre pas les actions et ne doit pas servir de preuve pour elles. Les tests HTTP multilingues ne remplacent pas ces contrôles visuels. Les données fictives utilisées pour la revue sont retirées après capture.
