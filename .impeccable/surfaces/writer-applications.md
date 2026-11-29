# Candidatures des rédacteurs — #41

Mode Operate. Extension code-led du système SleepTrack. Plan validé par David : motivation + CV PDF, liste admin, consultation, acceptation ou refus motivé ; FR/EN/ES et mobile. CV et décisions réservés à AdminUtilisateur et SuperAdmin. MaxCvSizeMb configurable (5 par défaut).

## Direction contract
THESIS : déposer une candidature privée, puis rendre une décision claire avec suppression du CV.
OWN-WORLD : tokens et composants admin existants, Inter pour texte et chiffres, Fraunces pour h1 ; aucune nouvelle palette ni raster.
STORY : formulaire membre avec limites et confidentialité ; état personnel ; liste admin des candidatures puis détail motivation/CV/décision. Aucun aperçu public du CV.
FIRST VIEWPORT : h1 et explication, formulaire vertical côté membre ; navigation admin, titre et liste de lignes côté examen. Détail en sections motivation et décision, formulaires d’acceptation et refus distincts.
FORM : seed: none (pinned) — plan et limite configurable explicitement validés, système partagé conservé.
QUALITY BAR : trois langues, clair/sombre, 375/1280, focus visible, erreurs reliées, re-sélection du fichier expliquée ; CV inaccessible aux tiers, limites vérifiées côté serveur, suppression atomique et pas de double décision.
FINISH : unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance

Extension ordinaire : préserver l’absence de DESIGN.md et comparer le système existant. Aucun nouveau raster. Renouvellement après refus hors périmètre (#51).

## Revue finale du 28 novembre 2026

Revue statique indépendante et comparaison documentaire effectuées. Deux points corrigés : retour au formulaire avec erreur localisée pour les requêtes trop volumineuses et chiffres tabulaires sur toute la surface. Verdict favorable limité à ces contrôles statiques. Aucun ignore ajouté. Aucun nouveau raster ni changement de système ; absence de DESIGN.md préservée.

Validation rendue encore ouverte : CUA indisponible dans la session. Clair/sombre, 375/1280, FR/EN/ES, contraste effectif et clavier restent à contrôler dans le navigateur. Tests backend : 690 réussis, 2 Mailpit ignorés ; migration locale appliquée et modèle sans changement en attente.
