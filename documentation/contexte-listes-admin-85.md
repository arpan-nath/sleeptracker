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

## Candidatures fictives pour les tests manuels

Depuis `backend-dotnet/sleeptracker/`, en Development :

```bash
dotnet run --project sleeptracker -- --seed-manual-writer-applications
```

La commande ponctuelle ajoute jusqu’à 60 comptes dédiés, puis quitte :

- `candidature-001@sleeptracker.example` à `candidature-024@sleeptracker.example` : en attente, avec CV PDF fictif.
- `candidature-025@sleeptracker.example` à `candidature-048@sleeptracker.example` : refusées, avec motifs variés et date de décision.
- `candidature-049@sleeptracker.example` à `candidature-060@sleeptracker.example` : acceptées, rôle User + Redacteur, CV supprimé.

Mot de passe de développement : `SleepTracker123!`. Les dates de candidature sont réparties sur les 90 jours précédant la première exécution ; les dates de création des comptes et de décision restent cohérentes. Les événements fictifs sont identifiés dans le journal d’audit. Rechercher `candidature-` dans l’administration pour isoler ce jeu. Les 24 candidatures en attente et les 24 refusées permettent de vérifier deux pages pour chaque filtre.

Un compte déjà présent est ignoré : une réexécution ne réinitialise ni ses dates ni les décisions prises pendant les tests. La commande est interdite hors Development et exige un SuperAdmin actif. Elle ne génère pas de rapports et ne contacte pas l’IA.

## Validation des formulaires Razor

Les formulaires de création de comptes, d’édition des articles et du matériel, ainsi que les motifs de refus des articles et candidatures, utilisent une validation progressive commune. Les messages apparaissent sous les champs à leur sortie ou après une tentative d’envoi ; la saisie corrige ensuite le message sans rechargement. L’envoi invalide place le focus sur le premier champ concerné. Les services conservent l’autorité pour les droits, doublons et règles métier, même sans JavaScript.

Contrôles immédiats : champs obligatoires (espaces seuls refusés), longueurs déjà prévues, adresse courriel, URL HTTP(S) sans identifiants, ordre entier, slug, longueur des tags, confirmation du mot de passe et politique Identity, date de naissance et au moins un rôle. Les champs du profil sont ignorés lorsque le compte possède uniquement des rôles administratifs. Aucun nouveau plafond métier n’est introduit pour les corps d’articles ou les descriptions.

Vérification Chrome sur les réponses Razor de test : FR/EN/ES, 375 px sombre et 1280 px clair, erreurs puis corrections, focus du premier champ, profil conditionnel, absence de débordement et d’erreurs JavaScript. Les mutations côté serveur sont testées séparément par HTTP : URL avec identifiants et confirmation incorrecte sont refusées sans créer d’enregistrement. Les exports HTML de contrôle sont temporaires et ne font pas partie du dépôt.
