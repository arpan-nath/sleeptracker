# Conservation du contexte des listes admin — #85

Les liens et formulaires des articles, du matériel et des candidatures transmettent la recherche, les filtres et la page dans `returnUrl`. Annuler ou revenir à la liste retrouve ce contexte. Les erreurs de validation gardent le même retour. La décision sur une candidature mène toujours à sa fiche, dont le lien de retour conserve le contexte.

Le filtre MVC `AdminListContextAttribute`, appliqué uniquement aux trois contrôleurs concernés, reconstruit la destination depuis le chemin de leur action Index et leurs paramètres autorisés. Les destinations externes, les autres sections, les chemins modifiés et les paramètres étrangers sont écartés. Les paramètres répétés sont ignorés. Aucun stockage partagé entre onglets ni dépendance au Referer.

La pagination existante ramène une page devenue vide à la dernière page valide après une action. Le bouton de création, situé hors de la région remplacée par le filtrage dynamique, reçoit également le lien actualisé de la réponse Razor. La recherche reste soumise par le bouton ou Entrée.

## Validation

- Tests HTTP avec cookies Identity et antiforgery : articles, création/modification/suppression du matériel, acceptation/refus des candidatures, erreurs, annulation et page vidée.
- Tests des destinations externes, chemins traversants, autre section, paramètres étrangers et répétés.
- Chrome headless : pages Razor produites par les tests, à 375 px en sombre et 1280 px en clair ; pas de débordement horizontal. Inspection de la liste et de l’éditeur d’articles, du matériel et de la fiche de candidature.
- Interaction de filtrage dynamique dans Chrome : une réponse Razor de test est interceptée pour vérifier que « Nouveau produit » reprend le nouveau filtre. Les mutations sont vérifiées par les tests HTTP ; les captures ne constituent pas une session manuelle complète sur la base SQL.
- Styles, libellés FR/EN/ES et contrôles natifs conservés. Aucun ignore impeccable ajouté.

Hors périmètre : gestion des comptes, journal d’audit et statistiques. Aucun schéma de données modifié.
