# Page d'accueil « Une nuit » (issue #59)

La page d'accueil (`/`) remplace la page par défaut d'ASP.NET. L'équipe a retenu la **variante C, « Une nuit »**, parmi les trois maquettes de `documentation/templates/home-variantes/`. Cette variante garde les polices actuelles : Fraunces pour les titres, Inter pour le texte et les chiffres.

| Fichier | Rôle |
|---|---|
| `Views/Home/Index.cshtml` | Contenu, liens d'action, données d'exemple et tableau accessible du journal |
| `Models/HomeViewModel.cs` | Règles affichées par la page, lues dans le code et la configuration |
| `wwwroot/css/pages/home.css` | Styles de la page, avec les tokens seulement |
| `wwwroot/js/pages/home.js` | Horloge et ciel liés au défilement, dessin du journal, entrées animées |
| `wwwroot/img/home/nuit-{22h,03h,07h}.webp` | Ciels de la maquette, des images de synthèse sans personne réelle |

## Contenu

- **La nuit**. Le haut de page suit une nuit de 22 h à 7 h. En défilant, le ciel passe du crépuscule à l'aube et une horloge avance. Chaque moment montre ce que l'on note :
  1. les habitudes ;
  2. le coucher et l'endormissement ;
  3. les réveils ;
  4. le lever et les notes ;
  5. le score, détaillé en Durée, Qualité et Régularité, avec le calcul de la durée réelle.
- **Au fil des semaines**. Les tendances sur 7, 30 ou 90 jours et la régularité calculée sur la fenêtre du score, avec un journal de 14 nuits.
- **Rapports et crédits**. Le suivi est gratuit, avec des crédits offerts à l'inscription. Le forfait et son prix sont présentés à côté.
- **Liens** vers les articles et le matériel.
- **Appel final** (l'aube), puis la mention « jamais un diagnostic médical ».

Le message « Votre compte et vos données personnelles ont été supprimés » (TempData `AccountDeleted`, #32) reste affiché en haut de la page.

## Aucun chiffre inventé

Les règles citées par la page ne sont jamais recopiées à la main. Elles sont lues à la source, pour que la page ne contredise ni la page Crédits ni le calcul du score :

| Règle | Source |
|---|---|
| Crédits offerts | `RegistrationRules.FreeCredits` |
| Forfait | Premier forfait actif en base (`ICreditService.GetActivePackagesAsync`). Sans forfait actif, la colonne n'affiche pas de prix. |
| Minutes par réveil | `Scoring:MinutesPerAwakening` |
| Fenêtre de régularité | `Scoring:Routine:WindowDays` |
| Points du score | Constantes de `SleepScoreCalculator` |

Les valeurs d'une nuit type (score 74, journal de 14 nuits) portent la pastille « Exemple ». Il n'y a ni nombre d'utilisateurs ni témoignage.

## Liens selon la connexion

| | Visiteur | Utilisateur connecté |
|---|---|---|
| Haut de page | Commencer gratuitement (inscription) | Ouvrir mon tableau de bord |
| Tarifs | Créer mon compte | Voir mes crédits |
| Aube | Commencer gratuitement, J'ai déjà un compte (connexion) | Noter ma nuit (suivi) |

## Heures et langues

Les textes sont en FR, EN et ES. Les clés sont dans les trois fichiers `.resx`. Les heures suivent la langue :

| Langue | Format | Exemple |
|---|---|---|
| Français | Écriture française | « 22 h 40 » |
| Anglais | Format court, heure pleine sans « :00 » | « 10:40 PM », « 10 PM » |
| Espagnol | Format court | « 22:40 » |

L'horloge animée utilise le même format, avec `Intl.DateTimeFormat`.

## Animations et accessibilité

- **Animations** : anime.js v4, chacune de 400 ms au plus. La page fonctionne sans anime.js.
- **Mouvement réduit** (`prefers-reduced-motion`) : ni entrée animée ni déplacement. Seuls restent les fondus du ciel et des chapitres, qui indiquent l'heure de la nuit.
- **Journal des nuits** : le SVG a une description (`aria-label`). Le tableau « Afficher les données » est rendu par Razor et reste lisible sans JavaScript.
- **Scène décorative** : le ciel et l'horloge sont masqués aux lecteurs d'écran (`aria-hidden`). Une bande sombre à droite garde les heures lisibles sur l'horizon clair.
- **Clavier** : un chapitre qui reçoit le focus redevient entièrement visible.
- **Header** : la scène se colle juste sous le header collant, dont la hauteur est mesurée par `home.js`.

## Tokens

Les tokens nuit (`--st-night`, `--st-night-raised`, `--st-night-line`, `--st-night-text`, `--st-night-muted`, `--st-night-accent`, `--st-night-data`) et ciel (`--st-sky-dusk`, `--st-sky-night`, `--st-sky-dawn`) sont ajoutés dans `wwwroot/css/variables.css` et `documentation/templates/shared/variables.css`. Ils ont les mêmes valeurs en clair et en sombre, car ces sections restent sombres, ou claires pour l'aube, dans les deux thèmes.

## Tests

`sleeptracker.Tests/Integration/HomePageTests.cs` couvre :
- l'absence de texte par défaut d'ASP.NET ;
- un seul `h1` ;
- le forfait et les crédits lus en base ;
- la mention non médicale ;
- les 14 lignes du tableau ;
- les liens visiteur et connecté ;
- l'anglais et l'espagnol ;
- le message après la suppression du compte.
