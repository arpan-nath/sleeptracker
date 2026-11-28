# Administration du matériel — #39

Mode Operate. Extension code-first de l’administration existante, plan validé par David le 28 novembre 2026.

## Direction contract
THESIS : gérer les produits affiliés et lire leurs clics cumulés sans confondre clics, visiteurs et ventes.
OWN-WORLD : tokens SleepTrack, cartes et navigation admin conservés, Inter pour texte/chiffres tabulaires et Fraunces pour h1. Aucun nouvel asset.
STORY : liste triée comme la page publique, création/modification immédiates, confirmation explicite avant suppression définitive. Accès SuperAdmin/AdminMateriel.
FIRST VIEWPORT : navigation à gauche puis au-dessus sur mobile ; titre et action « Nouveau produit », lignes avec nom, catégorie, ordre et total de clics. Formulaire dédié avec aide sur les liens et rappel sans allégation de santé.
FORM : seed: none (pinned) — « oui je valide » pour CRUD, catégorie/ordre/image/lien HTTP(S), FR/EN/ES et mobile ; « Compteur total par produit » ajouté explicitement. Pas de statistiques par période ni de collecte de visiteurs.
QUALITY BAR : 375/1280, clair/sombre, trois langues, clavier, saisie conservée et erreurs associées ; antiforgery, restrictions des rôles, compteur atomique, URL invalide refusée, migration testée.
FINISH : unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance

Application du contrat de fin : extension ordinaire du système existant, sans changement de design global approuvé. DESIGN.md reste absent ; la revue documentaire compare les tokens et composants sans créer de nouveau système. Aucun raster créé, donc aucune provenance supplémentaire à embarquer.
