# Page d'accueil : 3 variantes à comparer

Maquettes statiques (même format que `documentation/templates/home/`), à ouvrir directement dans le navigateur :
`index.html` pour les liens, ou chaque fichier `a-veille/a-veille.html`, `b-lucide/b-lucide.html`, `c-une-nuit/c-une-nuit.html`.
Le thème suit `prefers-color-scheme` ou `localStorage["st-theme"]` (`light` / `dark`). Pas de header ni de footer, comme les autres templates.

## Ce qui freine la home actuelle

Revue faite avec les guides d'impeccable (critique, craft-floor, animate, typeset), en mode dégradé : le lanceur d'impeccable n'a pas pu tourner, donc ni `impeccable detect` ni le score automatique.

| Priorité | Problème | Pourquoi c'est gênant |
|---|---|---|
| P1 | Le hero ne montre pas le produit : photo d'une personne au lit + slogan géant | Rien n'explique ce qu'on obtient (le score). La page pourrait être celle de n'importe quelle app de sommeil. |
| P1 | Faux chiffres (2 800 utilisateurs, 68 000 nuits, 4,8/5) et faux témoignages | Même marqués « Exemple », ils affaiblissent la confiance ; une page de lancement doit prouver par le produit, pas par des chiffres inventés. |
| P1 | Libellés « Blog » et « Boutique », mention des j'aime / commentaires | Contredit la décision d'équipe (« Articles », « Matériel ») et le cahier des charges. |
| P2 | Le Score de Sommeil (Durée 40 + Qualité 30 + Régularité 30) n'est jamais expliqué | C'est la règle métier centrale et l'argument le plus fort. |
| P2 | Suivi des habitudes absent de la liste des fonctionnalités | Section C du cahier des charges. |
| P2 | Structure de gabarit : 4 cartes icône + 3 étapes 01/02/03 + 3 témoignages + 2 tarifs | Même rythme partout, aucune section ne se détache. |
| P2 | Titres très grands (jusqu'à 6 rem) en Fraunces gras | Trop lourd (retour de l'équipe). |
| P3 | Animations : un seul fondu identique sur chaque bloc, 650 ms et 1 400 ms | Au-dessus des 400 ms de CLAUDE.md, et pas de moment fort. |
| P3 | Couleurs en dur dans `home.css` (`--st-night`, ombres) | Contraire à CLAUDE.md. |

## Les trois directions

Toutes gardent la palette (corail pour les actions, violet pour les données, nuit `#12141c`, fond pêche), Bootstrap 5.3, `.btn-st` / `.btn-st-ghost`, et le même contenu réel : suivi du sommeil, habitudes, score expliqué, tendances 7/30/90 jours, temps réel, rapports en crédits (10 offerts, 30 pour 10 $ US), articles, matériel, mention non médicale. Aucun faux chiffre : les données de démonstration portent la pastille « Exemple ».

| | A · Veille | B · Lucide | C · Une nuit |
|---|---|---|---|
| Inspiration | AI Mental Health Landing Page | Lucid (transitions, grille) | Lucid (transitions) |
| Idée | Le hero montre l'outil au travail : une image centrale (lune posée sur un oreiller) entourée de panneaux d'instruments (score, durée réelle, régularité). | Le matin, en clair : titre qui s'écrit, nuit racontée en 4 temps (onglets avec point qui avance), grille éditoriale avec résumé IA. | Le haut de page est une nuit : en défilant, le ciel passe du crépuscule à l'aube et une horloge avance de 22 h à 7 h, un moment par écran. |
| Typographie | Geist 500 + Geist Mono pour les mesures. Titre 2,75 rem max. | Figtree 300–400, titres légers, 3 rem max. | Polices actuelles (Fraunces 500 + Inter), 2,75 rem max. |
| Animation signature | Les instruments s'allument : image qui sort du flou, titre dévoilé, panneaux qui se déplient, barres et score qui se remplissent. | Titre lettre par lettre (flou vers net), point du calendrier qui glisse, tuiles dévoilées, résumé IA mot à mot. | Fondus du ciel liés au défilement, horloge, chapitre courant mis en avant. |
| Points forts | Prouve le produit dès le premier écran ; le calcul est expliqué ligne par ligne. | La plus douce et la plus lisible ; très proche de la référence Lucid. | La plus mémorable ; raconte exactement ce qu'on note et quand. |
| Risques | Sombre et dense ; le hero demande une image forte. | Plus « vitrine » que produit ; grille plus longue à maintenir en Razor. | Défilement long avant les tarifs ; effet à bien tester sur mobile. |
| Décision d'équipe | Nouvelles polices | Nouvelle police | Aucune pour les polices |

## À valider en équipe avant intégration (CLAUDE.md)

- **Polices** : A (Geist + Geist Mono) et B (Figtree) changent les polices ; C garde Fraunces + Inter.
- **Tokens** dans `tokens-proposes.css` (seul fichier avec des valeurs en dur) : couleurs « nuit » fixes dans les deux thèmes, ciel de la variante C, rayons des grands panneaux de B. Il contient aussi une copie des tokens de carte et de données (`--st-card-*`, `--st-data`, `--st-track`…) qui existent déjà dans `wwwroot/css/variables.css` mais pas encore dans `shared/variables.css`.
- **Contenu** : retrait des faux chiffres et témoignages, « Articles » / « Matériel » partout.
- Dans `shared/components.css`, la règle globale `.btn` utilise encore `--font-body` (ancien système) : les variantes la redéfinissent pour que les boutons prennent la bonne police.

## Vérifié

Rendu à 1280 px et 375 px sans défilement horizontal, thèmes clair et sombre, `prefers-reduced-motion` (aucun déplacement, contenu complet), fonctionnement sans anime.js, un seul `h1`, onglets de B au clavier (flèches, Début, Fin), contraste du texte sur les images (texte courant ≥ 4,5:1, grands titres ≥ 3:1). Chaque animation dure 400 ms au plus ; les séquences enchaînées durent environ 1,5 s.

À faire sur la variante choisie, une fois impeccable installé : `/impeccable critique` puis `/impeccable audit` et `/impeccable polish`, puis l'intégration dans `Views/Home/Index.cshtml` avec `@Localizer` (clés dans les 3 `.resx`).

## Images

Générées avec Higgsfield (modèle `z_image`), converties en WebP. Ce sont des images de synthèse : aucune personne réelle.

| Fichier | Prompt |
|---|---|
| `a-veille/img/veille-hero.webp` | Cinematic still-life photograph: a softly glowing pale crescent moon, sculpted from matte white plaster, resting on a crumpled white linen pillow at the exact center of the frame. Warm amber light from the right side grazes the moon and the folds of the pillow, a faint cool blue haze drifts low around the pillow. Very dark warm charcoal-navy background, matte and almost black, the left and right thirds of the frame empty. Fine film grain, shallow depth of field, quiet, poetic and serious mood. No people, no text, no logos, no stars. |
| `b-lucide/img/lucide-ciel.webp` | Soft pastel dawn sky photographed just before sunrise: layered cumulus clouds in pale peach, blush pink and soft lavender, a faint pale moon still visible high on the right side. Calm and airy, lots of soft open sky in the upper left area. Gentle haze, fine film grain, editorial wellness photography. Palette: peach, blush, lavender, warm white. No text, no birds, no buildings, no people, no sun disc. |
| `b-lucide/img/lucide-dormeur.webp` | Editorial photograph, close-up of a young adult sleeping peacefully on their side in rumpled white linen sheets, face partly hidden by the duvet, soft early-morning window light, warm peach and cream tones, shallow depth of field, calm and intimate, natural skin texture, fine film grain. No text, no phone. |
| `b-lucide/img/lucide-matin.webp` | Minimal still life photograph on a linen-covered bedside table at dawn: a glass of water, a small closed paper notebook with a pencil resting on it, soft peach morning light and long gentle shadows on a pale lavender wall. Calm, editorial, airy, fine film grain. No phone, no text, no logos. |
| `c-une-nuit/img/nuit-22h.webp` | Wide landscape photograph of a perfectly calm lake at dusk around 10 pm, horizon line exactly at one third from the bottom, low dark hills on the far shore, sky a smooth deep gradient from warm peach at the horizon to indigo at the top, the lake reflects the sky like a mirror, a few faint first stars. Minimal, symmetrical, cinematic, fine film grain. No people, no boats, no buildings, no text. |
| `c-une-nuit/img/nuit-03h.webp` | Wide landscape photograph of a perfectly calm lake in the middle of the night around 3 am, horizon line exactly at one third from the bottom, low black hills on the far shore, deep navy night sky full of soft stars, a thin crescent moon high on the right reflected in the still water. Minimal, symmetrical, cinematic, fine film grain. No people, no boats, no buildings, no text. |
| `c-une-nuit/img/nuit-07h.webp` | Wide landscape photograph of a perfectly calm lake at sunrise around 7 am, horizon line exactly at one third from the bottom, low hills on the far shore softened by morning mist, sky a gentle gradient from pale gold and peach at the horizon to soft lavender blue at the top, light mist floating on the mirror-like water. Minimal, symmetrical, cinematic, fine film grain. No people, no boats, no buildings, no text, no visible sun disc. |
