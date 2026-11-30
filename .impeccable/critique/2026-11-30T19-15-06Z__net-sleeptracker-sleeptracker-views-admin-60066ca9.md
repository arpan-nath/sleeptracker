---
target: panneau d administration (admin dashboard)
total_score: 24
max_score: 40
na_heuristics: 
p0_count: 0
p1_count: 2
target_identity: "file:/Users/test/project_sleeptracker/backend-dotnet/sleeptracker/sleeptracker/Views/Admin"
timestamp: 2026-11-30T19-15-06Z
slug: net-sleeptracker-sleeptracker-views-admin-60066ca9
---
Method: dual-agent (A: revue design · B: détecteur + overlay navigateur)

## Design Health Score

| # | Heuristique | Score | Problème clé |
|---|---|---|---|
| 1 | Visibilité de l'état du système | 3 | Bons retours (role=status, aria-current, pagination), mais le formulaire d'article n'affiche pas son statut publié/brouillon. |
| 2 | Correspondance avec le monde réel | 3 | Jargon dev (« Slug », « Display order », « UTC ») ; dates EN ambiguës (10/12/2026). |
| 3 | Contrôle et liberté | 3 | Annuler et pages de confirmation présents ; pas d'annulation après Publish/Assign role. |
| 4 | Cohérence et standards | 2 | 4 feuilles CSS clonées qui divergent ; listes hors carte alors que vue d'ensemble et formulaires sont en cartes ; liens soulignés contrairement au dashboard. |
| 5 | Prévention des erreurs | 2 | « Assign role » SuperAdmin en un clic sans confirmation ; « Confirm deletion » du même style que « Save changes ». |
| 6 | Reconnaissance plutôt que rappel | 2 | Aucun filtre rôle/statut ; syntaxe du corps d'article sans aperçu. |
| 7 | Flexibilité et efficacité | 1 | Pas de tri, filtre, action groupée ni saut de page (55 pages en Next/Previous) ; Save seulement en bas d'un formulaire de 1854 px. |
| 8 | Esthétique et minimalisme | 2 | Hiérarchie plate : titre souligné, statut peu visible, 3 boutons fantômes de même poids par ligne. |
| 9 | Récupération des erreurs | 3 | Résumé d'erreurs avec ancres et aria-describedby ; mais style neutre identique à un message de succès. |
| 10 | Aide et documentation | 3 | Excellentes aides en ligne (clics, conséquences, santé) ; pas d'aide centrale. |
| **Total** | | **24/40** | **Acceptable** |

## Verdict de spécificité

LLM : le « skin » est bien SleepTrack (tokens, Fraunces/Inter, chiffres tabulaires, focus marque, clair/sombre propres), mais l'ossature est un échafaudage CRUD générique (titre, intro, pile de lignes, boutons fantômes). L'impression « pas moderne » vient de la mise en page, pas de la palette : lignes de 169-177 px (Users = 4901 px de haut pour 20 comptes), titres de ligne soulignés terracotta, statuts en texte gras au lieu de .st-chip, sidebar texte non collante sans icônes, et admin enfermé dans la coquille du site public (dégradé pêche plein écran, gros footer marketing).

Scan déterministe : CLI 0 constat sur 15 .cshtml (regex seulement, pas un résultat « propre »). Overlay sur les 5 listes à 1280 et sur /Admin et /Admin/Users à 375 : 2 vrais constats dans le header partagé — initiale de l'avatar #d9603b sur #242838 = 3,96:1 en sombre ; « SleepTrack » #d9603b à 16 px = 3,6-3,7:1 en clair à 375. Faux positifs : overused-font (Inter imposé par CLAUDE.md), straggler (dépend de la langue), body-text-viewport-edge (gouttière Bootstrap du footer). Aucun débordement horizontal. La revue A n'avait pas relevé les deux contrastes ; le détecteur ne voit aucun des problèmes de densité/hiérarchie.

## Points forts
1. Fidélité au système et accessibilité de base : un h1/main, tokens, contrastes OK en dehors du header, 0 débordement à 375.
2. Texte des conséquences exemplaire sur les pages de confirmation (suppression produit, sessions coupées au changement de rôle, garde-fou santé).
3. UI consciente des rôles : sidebar filtrée par permission, auto-revue interdite, aria-label contextualisés.

## Problèmes prioritaires
- [P1] Listes en piles de « fiches » sans contenant, illisibles pour un outil → carte + table dense ≥768 px (colonnes Titre/Statut/Date/Actions, etc.), lignes compactes sur mobile, statut en .st-chip (à promouvoir dans components.css, commit séparé), titres non soulignés, retirer le doublon titre/Edit. /impeccable layout, /impeccable distill.
- [P1] Rôles privilégiés attribués en un clic, état assigné porté seulement par le verbe du bouton → chip d'état par rôle + page de confirmation (modèle Suspend) au moins pour SuperAdmin et GestionnaireAdministrateur. /impeccable harden, /impeccable clarify.
- [P2] Actions destructives stylées comme les actions sûres → libellé avec l'objet, Delete isolé en fin de ligne ; un .btn-st-danger + tokens --st-danger* = décision d'équipe. /impeccable harden.
- [P2] 4 feuilles CSS admin clonées qui divergent → factoriser dans admin.css (.st-admin__panel/row/actions/notice/chip). /impeccable distill.
- [P2] Vue d'ensemble = impasse (3 compteurs sans lien, rien « à traiter ») → cartes cliquables vers les sections ; bloc « En attente » = à valider avec le cahier des charges et l'équipe. /impeccable shape.

## Red flags par persona
- Alex (expert) : recherche courriel seulement sur 1083 comptes, 55 pages en Next, aucune action groupée, Save en bas d'un long formulaire.
- Sam (accessibilité) : état des rôles non exposé programmatiquement, erreur et succès visuellement identiques, avatar à 3,96:1 en sombre.
- Riley (cas limites) : « Page 1 of 1 » sur un état vide, « 1083 accounts found » sans recherche, dates EN ambiguës.
- Nadia (AdminMateriel seule) : vue d'ensemble hors de son domaine, total de clics noyé dans un paragraphe, pas de vignette produit, aide sur les clics collée au premier produit.

## Observations mineures
Sidebar non collante (admin.css) ; navigation mobile en 3 lignes de pastilles (148 px avant le h1) ; double bordure sur la dernière ligne de rôle ; Review et Details candidatures en balisage compressé ; aucune icône SVG ; h1 Fraunces 2,2 rem lourd pour un outil ; boutons-liens au libellé mal centré (display block au lieu d'inline-flex).

## Questions
1. Pourquoi l'admin hérite-t-il du dégradé pêche et du footer marketing ? Une variante de _Layout plus sobre sur les mêmes tokens ?
2. Que doit faire un admin dans ses 10 premières secondes sur /Admin : lire trois totaux, ou voir ce qui attend une décision ?
3. Est-il normal que donner SuperAdmin demande moins d'effort que supprimer un oreiller du catalogue ?
