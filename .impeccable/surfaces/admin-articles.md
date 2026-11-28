# Administration des articles — #38

Mode Operate. Extension code-first du système admin existant, sans comp, nouveaux assets ni changement de palette.

Plan et rôles confirmés par David : liste avec état et actions, formulaire dédié titre/slug/type/résumé/corps/image/tags, publication/dépublication, page de confirmation avant suppression ; SuperAdmin et AdminArticle uniquement ; FR/EN/ES et mobile.

THESIS : rédiger un brouillon, corriger puis publier un article avec une distinction explicite entre sauvegarde et publication.
OWN-WORLD : tokens SleepTrack, Inter, Fraunces pour h1, header/footer et sidebar existants. Aucun éditeur HTML, aucun CRUD pour rédacteurs hors scope.
STORY : liste ordonnée par titre, statut textuel, actions contextuelles ; formulaire avec aides proches des champs ; confirmation de suppression avec titre exact et conséquences.
FIRST VIEWPORT : titre et création en haut de liste ; titre et avertissement de publication en haut du formulaire ; navigation admin à gauche, puis au-dessus du contenu sur mobile.
FORM : seed: none (pinned), plan confirmé ; layout admin conservé, liste de lignes et actions flexibles, formulaire vertical avec type/slug sur une rangée aux grandes tailles, aucun bouton seulement iconique. Les écritures passent par POST avec antiforgery.
QUALITY BAR : 375/1280, clair/sombre, trois langues, un h1/main, focus marque, erreurs reliées par aria-describedby et saisie conservée. Tests HTTP avec vrai cookie Identity, SQL réel pour validation manuelle si possible. Les données des captures de test doivent être identifiées comme fixtures.
