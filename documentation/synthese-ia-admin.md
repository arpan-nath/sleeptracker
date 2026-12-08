# Synthèse IA des statistiques admin — #87

Le panneau « Rapport IA administratif » se trouve sous la navigation latérale de toutes les pages admin. Il fournit un bilan général, un constat et des éléments à examiner pour chaque section autorisée, puis les limites du rapport. Les chiffres de référence sont affichés directement à partir de la réponse du serveur, indépendamment du texte généré.

Sur la vue d’ensemble, le rapport suit la période sélectionnée. Sur les autres pages, il utilise les 30 derniers jours UTC, indiqués avant la génération. Un changement de filtres invalide le rapport affiché. Le panneau reste dans la colonne de navigation sur ordinateur et rejoint le flux normal sur mobile ; le résultat long est défilant au clavier.

| Rôle | Sections du rapport |
|---|---|
| SuperAdmin | Comptes, rapports, crédits, articles et matériel |
| AdminUtilisateur | Comptes et rapports |
| GestionnaireAdministrateur | Comptes |
| AdminArticle | Articles |
| AdminMateriel | Matériel |

Les rôles cumulés réunissent leurs périmètres. AdminMateriel reçoit un bilan du catalogue et des clics cumulés, sans inventer une évolution temporelle des clics.

## Données et droits

Le serveur recalcule les statistiques à partir du compte connecté et relit ses rôles dans SQL. L’appel à Ollama contient uniquement la langue et des énoncés factuels regroupés par section autorisée : totaux observés, différences et pourcentages calculés quand la comparaison est valide, puis les compteurs autorisés des sections : comptes enregistrés/suspendus, candidatures en attente, rapports terminés, crédits achetés, articles en attente/publiés, produits et clics affiliés cumulés. Les dates sont affichées par l’application sans être envoyées au modèle. Les états actuels et les totaux historiques sont distincts des chiffres de période. Pour une comparaison incomplète, le total précédent et les écarts ne sont ni envoyés au modèle ni admis par la validation numérique (sauf si le même nombre figure ailleurs parmi les données autorisées). Ni identifiant de compte, ni courriel, ni titre d’article, ni notes, ni contenu utilisateur. Aucun outil/MCP ni accès SQL pour le modèle.

Les droits sont relus après l’appel : si le périmètre a changé ou si le compte est suspendu, le résultat n’est pas exposé. Les agrégats ne constituent pas un instantané transactionnel global ; une activité concurrente peut faire différer légèrement la synthèse des chiffres chargés précédemment sur la page.

## Configuration

Le service réutilise `Reports:Ai` (configuration validée existante) : `Provider=Ollama`, `BaseUrl=http://127.0.0.1:11434/`, `Model=qwen3:8b`, `TimeoutSeconds=120` par défaut. Auto et Disabled ne produisent aucune fausse synthèse de démonstration.

Depuis la solution backend :

```bash
Reports__Ai__Provider=Ollama dotnet run --project sleeptracker
```

Ollama doit être lancé et le modèle installé. L’interface fonctionne en FR/EN/ES. Aucun nouveau secret, aucune migration et aucun changement du frontend React.

## Protections et limites

- POST `/Admin/Summary`, antiforgery, politique admin, absence de cache et deux requêtes par minute par compte.
- Les seules entrées client sont les dates et le regroupement ; aucun total ni prompt transmis par le navigateur n’est utilisé.
- Réponse Ollama non diffusée en streaming, JSON structuré strict, une section exactement par périmètre autorisé ; limites de 1 000 caractères pour le bilan, 1 400 pour chaque constat, 800 pour chaque piste et 1 200 pour les limites ; limite de transport existante à 64 Kio, délai et annulation propagée, redirections HTTP désactivées.
- Les chiffres et dates cités doivent être présents dans les agrégats. Le HTML est rejeté et l’interface affiche le texte avec `textContent`.
- Ce contrôle ne prouve pas le sens des phrases : un chiffre autorisé peut être mal interprété. Le texte reste explicitement une interprétation à vérifier, sans causalité garantie. Les périodes partielles ont aussi un avertissement indépendant du modèle.
- Un changement de statistiques abandonne la réponse en cours. Les erreurs 422/403/429/503/504 ont un message localisé et une nouvelle tentative ; aucune exception brute n’est exposée.
- La synthèse requiert JavaScript, mais les statistiques et les tableaux restent consultables sans lui.

## Validation

Tests automatisés : matrice des rôles, absence de données personnelles dans le contrat, retrait de rôle pendant l’appel, fournisseur désactivé, JSON et chiffres invalides, dates étrangères, timeout, annulation, antiforgery, absence de cache, limite distincte par compte.

Essai local explicite avec de vrais appels à Qwen et des agrégats fictifs :

```bash
SLEEPTRACK_TEST_ADMIN_OLLAMA=1 dotnet test --filter FullyQualifiedName~Ollama_local_produit_une_synthese
```

L’essai Ollama couvre les trois langues et un rapport de cinq sections avec une période partielle et de grands compteurs. Il vérifie le contrat, pas la justesse sémantique de chaque phrase. Qwen peut encore confondre les portées temporelles ou qualifier une tendance sans preuve : les chiffres serveur et l’avertissement restent nécessaires. Aucun ignore impeccable ajouté.

Vérification visuelle du panneau Razor sous la navigation, génération réelle sur les données fictives locales, affichage mobile à 375 px et bureau à 1280 px, clair et sombre. Le rapport complet conserve un défilement interne pour limiter sa hauteur.

## Conservation du dernier rapport

Le serveur conserve au plus 200 derniers rapports en mémoire, un par compte, pendant 30 minutes sans prolongation à la lecture. Un redémarrage ou une éviction du cache les efface. Aucun rapport n’est stocké dans localStorage ni dans la base.

Un changement de langue ne fait pas disparaître le rapport. Les chiffres, la période et l’heure de génération restent ceux de l’original ; seule la prose IA est réécrite dans la nouvelle langue, à partir exactement des mêmes données. Cette version est conservée pour cette langue dans la même entrée, sans prolonger les 30 minutes, et n’ajoute aucune trace au journal. Si l’IA est indisponible, la prose d’origine est affichée ; l’échec est retenu pour cette langue pendant une minute (sans prolonger les 30 minutes), puis une nouvelle tentative a lieu à la lecture suivante. Les droits et les rôles sont relus après l’appel à l’IA, qu’il réussisse ou non. Une nouvelle génération remplace l’original et efface ses versions traduites.

`GET /Admin/LatestSummary` relit les droits et le statut du compte avant toute restitution, avec `Cache-Control: no-store`. Un changement de rôles invalide l’entrée. Sur la vue d’ensemble, le rapport doit correspondre aux dates et au regroupement sélectionnés ; sur les autres pages, sa période d’origine est affichée. Sa date de génération et un avertissement indiquent que les données peuvent avoir changé. « Actualiser mon rapport » reste une action manuelle, soumise à la limite existante.

## Passer du constat à la liste

Chaque section propose les liens correspondant à ses compteurs autorisés non nuls : candidatures en attente, comptes suspendus, articles soumis/publiés et catalogue matériel. Les liens utilisent les filtres des pages existantes. Leurs destinations viennent de Razor, jamais de Qwen. Ils ouvrent uniquement des listes ; toute décision et toute modification restent manuelles et soumises aux autorisations des contrôleurs.

## Lecture agrandie

Après génération ou restauration, « Agrandir le rapport » ouvre le même contenu dans une fenêtre de lecture large, plein écran sur petit mobile. Les dates, les limites et les liens restent disponibles sans nouvel appel à Ollama. Le bouton de fermeture et Échap ramènent le focus sur le bouton d’ouverture. Un changement de période ou une actualisation ferme et vide cette copie pour éviter un rapport périmé dans la fenêtre.

## Aperçu et export PDF

« Aperçu PDF » compose un PDF à partir du rapport conservé, sans nouvelle génération ; seule une version traduite encore absente sollicite l’IA. Le document contient la période, l'heure de génération, les chiffres de référence, les constats et les limites. Ses libellés et sa prose suivent la langue active de l’interface. La pagination et les polices embarquées prennent en charge les accents FR/EN/ES.

`GET /Admin/SummaryPdf` exige la date de génération exacte et revérifie le compte actif et ses rôles avant et après composition. Une version expirée, remplacée ou absente retourne 410. La réponse n'est pas mise en cache HTTP. L'aperçu utilise une URL temporaire du navigateur ; le bouton de téléchargement reprend exactement ces mêmes octets. La fermeture libère cette URL. Un lien permet d'ouvrir l'aperçu dans un nouvel onglet si le lecteur intégré du navigateur n'est pas disponible.


## À examiner aujourd’hui

Le rapport distingue le bilan de la période sélectionnée des éléments actuels à examiner. Le backend sélectionne, dans cet ordre, les candidatures en attente, les articles soumis, puis les suppressions et actions sensibles enregistrées depuis minuit UTC jusqu’au début de la génération. Chaque groupe est limité aux permissions du compte et à la portée de son journal d’audit. Les groupes à zéro sont omis ; un état vide ne signifie pas que tout le travail administratif est terminé.

Les candidatures affichent l’ancienneté de la plus ancienne demande en attente. L’ancienneté des articles n’est pas disponible dans le modèle actuel et n’est pas inventée. L’ordre est un ordre de lecture, pas une notation d’urgence : aucun seuil métier ni échéance n’est ajouté.

L’IA reçoit uniquement les clés de groupe, compteurs et anciennetés calculés. Aucun contenu de candidature, CV, identifiant ou détail d’audit n’est transmis. Elle résume ces éléments sans ajouter de tâche ni exécuter d’action. Les liens vers les listes filtrées sont construits par l’application ; les liens d’audit conservent le type d’événement et la date UTC du bilan.

La section est aussi disponible dans la lecture agrandie et le PDF. Elle reflète l’instant de génération, pas une surveillance en direct ; actualiser le rapport recalcule les éléments. Le cache reste limité à 30 minutes et expire au changement de jour UTC pour éviter un « aujourd’hui » périmé. Les libellés sont disponibles en français, anglais et espagnol.

## Modes de comparaison

La vue d’ensemble distingue la **période analysée** et la **période de référence**. Le mode « Sans comparaison » conserve les statistiques choisies sans fournir de comparaison au modèle. Le mode « Période précédente » utilise l’intervalle immédiatement antérieur de même durée (comportement par défaut). Le mode « Période personnalisée » permet de choisir librement les deux dates de référence, y compris un intervalle postérieur à la période analysée ou qui la chevauche ; le chevauchement est indiqué à l’écran.

Les deux intervalles doivent être valides, sans date future et dans les limites de consultation. Les dates de référence ne sont obligatoires qu’en mode personnalisé. Si les durées diffèrent, les écarts de totaux et pourcentages ne sont pas présentés : le tableau fournit les moyennes par jour et leur écart, calculés côté serveur seulement sur des périodes complètes. Les comptes actifs étant distincts sur tout l’intervalle, leur total n’est pas divisé par le nombre de jours. Une moyenne d’activité quotidienne demanderait une mesure différente.

Le cache du rapport vérifie aussi le mode et les dates personnalisées. La lecture agrandie et le PDF indiquent la référence choisie. Les éléments « À examiner aujourd’hui » restent indépendants de ces intervalles. Les valeurs partielles ne permettent toujours pas de conclure à une évolution.

### Journalisation des générations

Chaque synthèse administrative réussie ajoute une action `GenerateAdminReport` dans la catégorie `Report`, classée comme activité courante. La trace conserve l’auteur, la date UTC de génération, les dates analysées, le mode de comparaison et les dates de référence éventuelles, sans contenu IA. Elle est sauvegardée après la vérification finale des droits et avant la mise en cache. Une consultation du cache ne crée pas de doublon ; un échec ne crée pas de trace de réussite. Les droits existants du journal restent inchangés : les rôles limités à la catégorie gestion des utilisateurs ne voient pas les traces de rapports.

Le bouton « Télécharger le PDF » passe par le serveur et ajoute `DownloadAdminReport` (activité courante), avec l’auteur, les périodes, l’horodatage du téléchargement et celui du rapport. L’aperçu ne crée pas cette trace. Un rapport expiré ou inaccessible ne peut pas être téléchargé par cette route et ne produit pas de trace de réussite. La trace indique la remise du PDF par l’application, pas la confirmation de son enregistrement sur disque ; les commandes natives du lecteur PDF sur l’aperçu local ne sont pas observables par le serveur.
