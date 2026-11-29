# Administration des utilisateurs — #40

Mode Operate, extension code-led de l’administration existante. Plan et hiérarchie des droits validés par David le 28 novembre 2026.

## Direction contract
THESIS : retrouver un compte et changer son accès avec des limites de rôle explicites, sans éditer ses données personnelles.
OWN-WORLD : tokens SleepTrack et layout admin, Inter pour texte/chiffres, Fraunces pour h1. Aucun asset nouveau.
STORY : recherche courriel et pagination, fiche statut/rôles, confirmation de suspension puis retour à la fiche avec résultat. Les changements sont audités.
FIRST VIEWPORT : sidebar à gauche, au-dessus sur mobile ; titre et recherche ; liste de comptes avec courriel/statut/rôles. Fiche en deux sections statut et rôles, commandes disponibles selon autorisation réelle.
FORM : seed: none (pinned) — David a confirmé liste/recherche/pagination, fiche, confirmation suspension, FR/EN/ES, et droits AdminUtilisateur pour comptes ordinaires, GestionnaireAdministrateur pour rôles spécialisés, SuperAdmin pour SuperAdmin. Auto-suspension et retrait de son propre rôle SuperAdmin interdits.
QUALITY BAR : 375/1280, clair/sombre, FR/EN/ES, clavier, vide et recherche longue. Audit atomique, absence d’escalade de privilèges, protection des accès déjà ouverts et seconde étape 2FA.
FINISH : unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance

Extension ordinaire sans changement approuvé de système : préserver l’absence de DESIGN.md, vérifier les composants existants. Aucun raster nouveau.
