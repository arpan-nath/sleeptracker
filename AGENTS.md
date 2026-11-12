# AGENTS.md

Guide pour les agents IA (Codex, Copilot, Cursor, etc.) dans ce dépôt. Même contenu que `CLAUDE.md`. Chaque membre de l'équipe a une copie identique de ce fichier à la racine du dépôt ; c'est ce qui garantit que tous les agents suivent les mêmes règles.

**Instruction pour l'agent :** ne modifie jamais `CLAUDE.md` ni `AGENTS.md`. Si une règle semble manquer, être contradictoire ou bloquer la tâche, signale-le au développeur pour qu'il en parle à l'équipe, au lieu d'éditer le fichier.

## Projet

SleepTracker (« SleepTrack » dans l'interface) : SaaS de suivi du sommeil, projet de session Applications Web 3 (420-G63-RO, Cégep de Rosemont). Code, commentaires, commits et langue par défaut de l'UI : français. L'app doit être localisée FR / EN / ES.

Références (à relire avant d'ajouter une fonctionnalité) :
- Cahier des charges : `documentation/cahier-des-charges/cahier_des_charges_sleeptrack_A26.pdf`
- Diagrammes UML / ER : `documentation/diagramme-uml/export/`
- Maquettes : `documentation/wireframes/`
- Templates HTML statiques des pages : `documentation/templates/<page>/`

Ne jamais inventer de champ ou de fonctionnalité absent du cahier des charges ou des diagrammes. Si c'est nécessaire, le signaler plutôt que l'ajouter.

## Structure

- `backend-dotnet/sleeptracker/` — solution .NET 10 (`sleeptracker.slnx`), un projet ASP.NET Core MVC dans `sleeptracker/`.
- `frontend-react/` — React 19 + TypeScript + Vite (sprint ultérieur).
- `documentation/` — cahier des charges, maquettes, UML, templates HTML.

## Commandes

Backend (depuis `backend-dotnet/sleeptracker/`) :
```bash
dotnet restore
dotnet build --configuration Release --no-restore   # identique à la CI
dotnet run --project sleeptracker                   # http://localhost:5175 (https : https://localhost:7073)
```

Frontend (depuis `frontend-react/`) :
```bash
npm install && npm run dev    # build : npm run build · lint : npm run lint
```

CI GitLab (`.gitlab-ci.yml`) : restore + build Release .NET 10 sur les MR et `main`; un build C# en échec bloque le merge. SAST et Secret Detection actifs. Aucun secret dans le dépôt (`dotnet user-secrets`).

## Backend — points clés

- **Localisation** : `Program.cs` déclare `ResourcesPath = "Resources"`, cultures `fr` (défaut), `en`, `es`, cookie en premier. `CultureController.Set` (POST + antiforgery) écrit le cookie. Tout texte d'UI passe par `IStringLocalizer<sleeptracker.SharedResource>` ; la clé est le texte anglais et doit être ajoutée dans les **trois** fichiers `Resources/SharedResource.{fr,en,es}.resx`.
- **Layout** : `Views/Shared/_Layout.cshtml` = `_Header` + `RenderBody()` + `_Footer`. Le header pointe déjà vers `Dashboard`, `Tracking`, `Credits`, `Reports`, `Articles`, `Equipment`, `Admin` et les pages Identity `/Account/...` : les nouveaux contrôleurs doivent reprendre ces noms.

---

## UI — règles obligatoires (toutes les pages)

Objectif : chaque page, peu importe qui la fait, doit avoir l'air de sortir du même designer.

### Source de vérité du design

1. `documentation/templates/shared/variables.css` — tokens (couleurs, polices, tailles, clair/sombre). Dans l'app MVC, ces tokens et composants sont repris dans `wwwroot/css/variables.css` et `wwwroot/css/components.css` (sans l'ancien système de variables) : tout ajout ou changement se fait dans les deux versions. Ne recopie jamais un fichier par-dessus l'autre : chacun peut contenir des tokens que l'autre n'a pas encore.
2. `documentation/templates/shared/components.css` — composants communs (boutons, logo, focus, transition de thème).
3. `DESIGN.md` à la racine (généré par impeccable, voir plus bas), s'il existe.
4. Pages de référence qui respectent bien le système : `dashboard/`, `habitudes/`, `reports/`. S'en inspirer pour toute nouvelle page.

À **ne pas** copier tant qu'elles ne sont pas corrigées (elles redéfinissent leur propre `:root` et des couleurs en dur) : `profil/`, `panneau-administrateur/`, `login/`, `inscription/`, `mot-de-passe-oublie/`, `2FAVerification/`. Quand tu touches à une de ces pages, migre-la vers les tokens partagés.

### Ordre de chargement (identique partout)

```html
<script>/* thème anti-flash : lit localStorage "st-theme", sinon prefers-color-scheme, pose data-bs-theme sur <html> */</script>
<link href="https://fonts.googleapis.com/css2?family=Fraunces:opsz,wght@9..144,700&family=Inter:wght@400;500;600;700&display=swap" rel="stylesheet"/>
<link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/bootstrap@5.3.3/dist/css/bootstrap.min.css"/>
<link rel="stylesheet" href="../shared/variables.css"/>
<link rel="stylesheet" href="../shared/components.css"/>
<link rel="stylesheet" href="<page>.css"/>
<!-- fin du body -->
<script src="https://cdn.jsdelivr.net/npm/bootstrap@5.3.3/dist/js/bootstrap.bundle.min.js"></script>
<script src="https://cdn.jsdelivr.net/npm/animejs@4.5.0/dist/bundles/anime.umd.min.js"></script>
<script src="<page>.js"></script>
```
Copier le `<head>` de `dashboard/dashboard.html` plutôt que de le réécrire.

### Couleurs, polices, tailles

- **Aucun `:root` et aucune couleur en dur (hex, rgb, hsl) dans le CSS d'une page.** Utiliser uniquement `var(--st-*)` et `var(--bs-*)`.
- Si un token manque : l'ajouter dans `shared/variables.css` **pour le clair et le sombre**, dans un commit séparé, et le mentionner dans la MR (ce fichier est partagé : risque de conflit).
- Corps de texte : `var(--st-font)` (Inter). Titres de marque / grands titres : `var(--st-font-brand)` (Fraunces). Aucune autre police.
- Chiffres : les grands chiffres mis en avant (score principal, KPI, solde de crédits) sont en Fraunces, comme dans `dashboard/` et `reports/`. Tous les autres chiffres (tableaux, listes, formulaires, détails d'un score) sont en Inter avec `font-variant-numeric: tabular-nums`.
- Couleur d'action : `--st-brand-strong` (fonds de boutons, liens en clair). `--st-brand` sert au logo et aux accents, pas au texte sur fond clair.
- Texte secondaire : `--st-muted`, puis `--st-subtle`. Fonds doux : `--st-soft`. Bordures de champs : `--st-control-border`, hauteur de champ `--st-control-h`.
- Fond de page : `--st-page-bg` (dégradé pêche en clair, uni en sombre) — déjà appliqué sur `body`, ne pas le redéfinir.
- Taille de base : 14 px mobile, 16 px dès 768 px (déjà dans `variables.css`). Utiliser des `rem`.

### Composants

- Boutons : `.btn .btn-st` (primaire), `.btn .btn-st-ghost` (secondaire). Ne pas créer d'autre style de bouton ni réutiliser `.btn-primary` bleu de Bootstrap.
- Utiliser la grille et les utilitaires Bootstrap 5.3 (`container-xxl`, `row`, `g-*`, `d-flex`…) avant d'écrire du CSS maison.
- Cartes : même rayon, même ombre légère que le tableau de bord. Ne pas inventer un nouveau style de carte par page.
- Icônes : SVG inline, `stroke="currentColor"`, 20 px, `aria-hidden="true"` (comme dans le header). Pas de nouvelle librairie d'icônes.
- Header et footer : ne jamais les recopier dans une page. Dans MVC, ce sont les partials `_Header` / `_Footer`.

### Nommage

- Préfixe `st-` sur toutes les classes maison, style BEM : `.st-dash`, `.st-brand__icon`, `.st-card--empty`.
- Hooks JS en attributs `data-st-*` (`data-st-theme-toggle`), jamais sur des classes de style.
- Textes utilisés en JS : dans un bloc `<script type="application/json" id="st-<page>-text">` (voir le dashboard), pour faciliter la localisation.

### Thème clair / sombre

- Thème via `data-bs-theme` sur `<html>`, stocké dans `localStorage["st-theme"]`. Ne pas utiliser `data-theme` ni d'autre mécanisme.
- Chaque page doit être vérifiée en clair **et** en sombre.

### Accessibilité (WCAG 2.1 AA — exigé par le cahier des charges)

- Contraste ≥ 4.5:1 pour le texte (3:1 pour les gros titres et éléments d'interface).
- Focus clavier visible aux couleurs de la marque (déjà dans `components.css`), jamais `outline: none` sans remplacement.
- Chaque champ a un `<label>`; erreurs de validation liées au champ (`aria-describedby`).
- Un seul `<h1>` par page, hiérarchie des titres respectée, `<main id="main">`.
- Graphiques (Chart.js) : fournir aussi un tableau de données accessible (voir le dashboard).

### Animations

- anime.js v4 seulement, et toujours optionnelles : la page doit fonctionner si anime.js n'est pas chargé.
- Respecter `prefers-reduced-motion` (aucune animation dans ce cas). Durées courtes (≤ 400 ms), pas de rebond / élastique.

### Responsive

- Mobile d'abord. Vérifier au minimum à 375 px et 1280 px, sans défilement horizontal.

### Textes et contenu

- Templates statiques : textes en français. Razor : jamais de texte en dur, toujours `@Localizer["..."]` + clé dans les 3 `.resx`.
- Prévoir que l'anglais et l'espagnol sont plus longs (boutons et menus ne doivent pas casser).
- Ne jamais présenter le score comme un diagnostic médical.

---

## Skill impeccable — obligatoire pour tout travail d'UI

Toute création, correction ou retouche d'interface (template HTML, vue Razor, composant React) se fait avec le skill **impeccable**.

Si impeccable n'est pas installé, **arrête-toi** et demande au développeur de l'installer depuis la racine du dépôt (l'installeur détecte l'outil utilisé) :
```bash
npx impeccable skills install
```

Selon l'outil, les commandes s'appellent différemment : `/impeccable audit` dans Claude Code, Cursor et Copilot ; `$impeccable audit` (ou via `/skills`) dans Codex. Redémarrer l'outil après l'installation.

Flux à suivre :

| Situation | Commandes |
|---|---|
| Nouvelle page | `/impeccable shape <page>` (plan validé avec le dev), puis construire, puis `/impeccable audit <page>` et `/impeccable polish <page>` |
| Corriger ou modifier une page existante | `/impeccable audit <page>`, corriger, puis `/impeccable polish <page>` |
| Revue avant Merge Request | `/impeccable critique <page>` + `/impeccable audit <page>` |
| Formulaires, erreurs, cas limites | `/impeccable harden <page>` |

**Priorité :** les recommandations d'impeccable ne remplacent jamais les tokens de `shared/variables.css`, `components.css` ni `DESIGN.md`. Si impeccable suggère de changer la palette, les polices, le fond dégradé ou le style des composants, **ne l'applique pas** : signale-le au développeur pour en discuter avec l'équipe.

---

## Conventions Git

- Une branche par issue GitLab, créée depuis l'issue : `<numéro>-feature-<description>` (ex. `7-feature-page-du-tableau-de-bord`).
- Merge Requests vers `developpement` (pas directement vers `main`).
- Commits en français : `<type> : <message> (#<numéro d'issue>)` — ex. `feature : ajoute l'état vide du tableau de bord (#7)`. Types : `feature`, `fix`, `documentation`, `ci`, `chore`.
- Avant une MR touchant l'UI : vérifier clair/sombre, 375 px / 1280 px, navigation au clavier, et aucune couleur en dur dans le CSS de la page.
