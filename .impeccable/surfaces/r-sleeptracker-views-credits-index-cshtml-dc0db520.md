---
version: 1
slug: "r-sleeptracker-views-credits-index-cshtml-dc0db520"
primary_target: "backend-dotnet/sleeptracker/sleeptracker/Views/Credits/Index.cshtml"
related_targets: []
---

# Crédits

Route /Credits, mode Operate, réalisation directement en code dans le système existant. Plan validé par le développeur. Utilisateur connecté : lire son solde, acheter le forfait actif, consulter ses transactions. Données réelles via ICreditService ; aucune annonce de succès basée sur un paramètre URL.

## Direction contract

THESIS: Rendre le solde et l’achat compréhensibles avant l’historique, sans transformer la page en catalogue promotionnel.

OWN-WORLD: Tokens partagés SleepTrack, titres Fraunces, texte et chiffres Inter ; cartes, boutons et espacements cohérents avec Dashboard. Header et footer communs.

STORY: Lire le solde actuel, comprendre qu’un crédit correspond à un rapport premium, acheter via Stripe ou examiner les transactions. Retours et erreurs donnent une prochaine action sûre.

FIRST VIEWPORT: Titre et explication à gauche, solde à droite sur ordinateur ; offre horizontale ensuite, historique sous l’offre. Sur mobile, blocs empilés et tableau compact. Action principale visible dans l’offre. La soumission indique le départ vers Stripe et évite les doubles clics ; aucun mouvement décoratif.

FORM: seed: none (pinned). Plan confirmé : « solde réel, forfait actif avec achat Stripe, historique et états vide/erreur, style du tableau de bord en clair/sombre et FR/EN/ES ».

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance

L’identité existante est conservée ; pas de remplacement de DESIGN.md ni d’image produite. Vérifier 375 et 1280 px, clair/sombre, clavier, trois langues, données vides, erreurs et absence de forfait.
