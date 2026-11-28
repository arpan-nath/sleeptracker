# Administration du matériel — #39

## Périmètre

Gestion des produits affiliés publics : liste, création, modification et suppression avec confirmation. La politique `AdminEquipmentAccess` autorise uniquement `SuperAdmin` et `AdminMateriel`. Le menu admin utilise la même restriction. Le formulaire modifie le nom, la description, la catégorie existante, l’ordre d’affichage, le lien affilié et l’image facultative. Les changements sont immédiatement publics.

Le formulaire rappelle de décrire les produits sans allégation de santé. Ce rappel ne constitue pas une modération automatique du texte. Les contenus sont encodés par Razor.

## Service, contrats et routes

`IAdminEquipmentService` et les DTO `AdminEquipmentDto` / `SaveEquipmentCommand` isolent les opérations métier du contrôleur Razor. Les résultats de sauvegarde exposent un statut et des erreurs par champ, réutilisables pour une future API.

| Route | Méthodes | Fonction |
|---|---|---|
| `/Admin/Equipment` | GET | Liste triée par ordre, nom puis identifiant, avec clics cumulés |
| `/Admin/Equipment/new` | GET / POST | Création |
| `/Admin/Equipment/{id}/edit` | GET / POST | Modification |
| `/Admin/Equipment/{id}/delete` | GET / POST | Confirmation puis suppression |
| `/Equipment/{id}/merchant` | GET | Comptage et redirection vers l’URL marchande enregistrée |

Les écritures admin exigent un jeton antiforgery. Les entrées invalides renvoient 400 avec saisie conservée et erreurs FR/EN/ES. Les produits inconnus renvoient 404. Le compteur, `IsFeatured` et `IsSponsored` ne sont pas liés au formulaire et sont conservés lors d’une modification. Une suppression retire les commentaires, les mentions J’aime et le compteur du produit ; elle conserve sa catégorie.

Les URL d’image et d’affiliation sont limitées à 1000 caractères et doivent être absolues HTTP(S), avec hôte et sans identifiants intégrés. Le serveur ne télécharge aucune image. Le nom est obligatoire et limité à 200 caractères ; description, catégorie et ordre entier sont obligatoires. Les nombres plus petits apparaissent d’abord sur la page publique, puis le nom départage les égalités.

## Compteur ajouté au périmètre

Ajout explicitement validé par David le 28 novembre 2026 et inscrit au ticket GitLab : `Equipment.AffiliateClickCount`, entier 64 bits initialisé à zéro. Le diagramme ER textuel est mis à jour ; les exports graphiques antérieurs ne représentent pas encore cet ajout.

Le bouton marchand passe maintenant par une route locale sans cache. Le service vérifie l’URL stockée puis exécute un incrément SQL atomique conditionné par l’identifiant et la même URL. Une URL invalide ou un produit absent n’entraîne ni redirection ni incrément. Si le produit ou son URL change entre lecture et mise à jour, la requête renvoie 404 et le visiteur peut recharger la liste.

Le total mesure les requêtes vers cette route, y compris les visites répétées et les robots éventuels. Il ne mesure ni les visiteurs uniques, ni les achats, ni la réussite du chargement du marchand. Aucune adresse IP ni identité de visiteur n’est ajoutée au modèle ou à un historique de clics. Pas de statistiques par période, de remise à zéro ou de suivi des conversions.

## Migration

Migration `20261128172700_CompteurClicsMateriel` : ajout de `AffiliateClickCount` (`bigint NOT NULL`, valeur initiale zéro pour les produits existants). Elle est appliquée et vérifiée sur SQL Server local. Avant de démarrer cette version sur une autre base, appliquer depuis la racine du dépôt :

```bash
dotnet ef database update --project backend-dotnet/sleeptracker/sleeptracker
```

Le retour arrière retire la colonne et perd ses totaux ; il n’est pas nécessaire pour une mise à jour normale.

## Validation

- Suite Release : 645 tests réussis, 2 tests Mailpit ignorés faute d’environnement dédié.
- Nouveaux tests service et HTTP : CRUD, permissions et navigation des six rôles, antiforgery, entrées invalides FR/EN/ES, ordre public, compteur non modifiable par formulaire, redirection sans cache et cascades de suppression.
- Essai SQL Server avec produit temporaire : 30 appels concurrents produisent 30 incréments ; une édition conserve ce total. Fixture supprimée après l’essai.
- 36 captures des trois écrans en FR/EN/ES, clair/sombre, 375/1280 px ; aucun débordement horizontal, un h1 par page. Captures supplémentaires édition préremplie et erreurs. Données de démonstration existantes provenant de `DemoEquipment`.
- Formulaire vide : quatre champs invalides, descriptions d’erreurs présentes ; navigation clavier du nom à la description avec focus visible.

Les captures de travail sont sous `.impeccable/review/admin-equipment/`, hors produit. Ces contrôles ne constituent pas un audit complet avec lecteur d’écran.

Revue Impeccable indépendante : verdict `ship` sur les 38 captures après correction d’une capture mal positionnée. Aucun problème matériel relevé ni nouvelle règle ignorée. La revue documentaire confirme le respect des tokens et composants existants ; aucun changement du système visuel global ni création de DESIGN.md pour cette extension.
