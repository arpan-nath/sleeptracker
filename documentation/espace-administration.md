# Espace d’administration — issue #37

## Services disponibles

`IAdminOverviewService.GetAsync(CancellationToken)` retourne `AdminOverviewDto` :

- `Registrations` : nombre de comptes actuellement conservés dans la base, tous rôles et statuts confondus. Ce n’est pas un historique des comptes supprimés.
- `GeneratedReports` : nombre de rapports terminés, avec un `PdfPath` non nul, comme dans les statistiques par période. Les demandes en cours sans PDF sont exclues.
- `SoldCredits` : somme des montants des transactions `Purchase`, y compris les achats anonymisés après suppression du compte. Les dons et dépenses sont exclus. Les commandes en attente ou annulées ne créent pas de transaction d’achat et ne sont donc pas comptées.

Les totaux couvrent toute la période disponible, sans filtre de dates. Les requêtes sont exécutées successivement ; elles ne constituent pas un instantané transactionnel si des écritures surviennent pendant leur lecture.

## Protection

La politique `AdminAccess.Policy` (`Administration`) exige une identité authentifiée et au moins un de ces rôles : `SuperAdmin`, `GestionnaireAdministrateur`, `AdminUtilisateur`, `AdminMateriel`, `AdminArticle`.

Elle protège le contrôleur de l’accueil `/Admin`. Le header partage la même liste de rôles. Les opérations spécialisées conservent leurs autorisations plus restrictives : le recalcul des scores reste réservé à `SuperAdmin`.

## Compte administrateur de démonstration

En environnement `Development` seulement, définir `Seed:AdminPassword` via `dotnet user-secrets` dans le projet MVC, puis redémarrer l’application. Le mot de passe doit respecter les règles Identity (au moins huit caractères avec majuscule, minuscule, chiffre et caractère spécial). Ne jamais mettre sa valeur dans le dépôt.

Le seed crée `admin@sleeptracker.local` avec le rôle `SuperAdmin`. Sans secret, il ne crée rien. Un compte existant à cette adresse n’est jamais promu, et son mot de passe n’est jamais remplacé au redémarrage.

Le même secret (`Seed:AdminPassword`) sert aussi à créer un compte de démonstration par rôle spécialisé, avec les mêmes garde-fous (développement seulement, rien sans secret, comptes existants jamais promus ni modifiés, e-mail confirmé, seed idempotent) :

| Compte | Rôle |
|---|---|
| `admin@sleeptracker.local` | `SuperAdmin` |
| `admin-utilisateurs@sleeptracker.local` | `AdminUtilisateur` |
| `admin-materiel@sleeptracker.local` | `AdminMateriel` |
| `admin-articles@sleeptracker.local` | `AdminArticle` |
| `gestionnaire-admins@sleeptracker.local` | `GestionnaireAdministrateur` |

## Interface et validation

`/Admin` utilise `_AdminLayout`, imbriqué dans le layout partagé, avec une navigation administrative et trois indicateurs. Les libellés existent en français, anglais et espagnol. Les pages de gestion restent hors périmètre de #37.

Les tests couvrent les totaux vides, achats anonymisés, exclusion des dons et dépenses, annulation, accès des cinq rôles via une vraie connexion Identity, redirection des visiteurs et refus des utilisateurs ordinaires, visibilité du lien Admin, ainsi que le seed limité au développement et son idempotence.

Validation locale du 27 novembre 2026 : connexion du compte de démonstration via Identity sur SQL Server, puis comparaison indépendante des trois agrégats SQL avec l’écran `/Admin` (2 comptes, 0 rapport, 30 crédits achetés dans cette base de développement). Ces valeurs sont un constat de test, jamais des valeurs affichées en dur.

## Séparation des espaces — issue #70

Tout compte portant au moins un rôle de `AdminAccess.Roles` appartient à l’espace administratif. Cette règle prime même si le compte cumule `User` ou `Redacteur`. Un rédacteur sans rôle administratif conserve le suivi du sommeil, les habitudes, les crédits, les rapports et la rédaction.

- Connexion, 2FA et code de récupération : arrivée des admins sur `/Admin`, même avec un retour demandé vers une page usager. Le retour local OIDC des usagers reste conservé.
- Navigation : header/footer administratifs, aucun retour au dashboard usager. Les menus de gestion restent filtrés selon les permissions spécialisées existantes.
- Une navigation GET vers les pages usager ou publiques de contenu redirige un admin vers `/Admin`. Les mutations correspondantes sont refusées avec HTTP 403. Les visiteurs non connectés conservent les pages publiques.
- Les API usager et le hub des scores refusent les admins avec HTTP 403. La politique consulte les rôles en base, y compris lorsque le jeton ne contient aucun rôle ou précède une attribution administrative. Quand un rôle administratif est confirmé, ce refus porte l’en-tête `X-SleepTrack-Space: admin` (jamais pour un jeton machine sans utilisateur) ; React quitte son interface pour `/Admin` seulement dans ce cas, les autres 403 (ex. compte suspendu) restant des erreurs ordinaires.
- Les admins conservent la déconnexion, le changement de langue/thème, la confidentialité (sans la section « Vos droits » ni le bouton « Mes données », réservés aux usagers) et la sécurité de leur compte (mot de passe, 2FA et codes de récupération). Le profil de sommeil et les données personnelles usager ne sont pas proposés. Aucun compte ni historique existant n’est supprimé ou migré.
- Pages d’erreur (404, 500) : un admin y trouve un retour vers l’administration, sans lien vers le tableau de bord ni les articles. La liste admin des articles ne propose plus « Lire l’article » (fiche publique inaccessible aux admins) ; le contenu reste consultable depuis « Modifier ».
- Aucun élargissement des droits entre `SuperAdmin`, `GestionnaireAdministrateur`, `AdminUtilisateur`, `AdminMateriel` et `AdminArticle`. Le webhook Stripe conserve sa validation indépendante par signature.

Validation : tests HTTP avec vraie connexion Identity pour les cinq rôles admin cumulés avec User/Redacteur, usager et rédacteur ; navigation, mutations, API sans claims de rôle et négociation SignalR. Contrôle visuel local sur base de test séparée à 375/1280 px en clair/sombre, et maintien de la sécurité du compte.

## Pont entre espaces — #78 (remplace la règle de priorité stricte de #70)

Un compte administratif qui possède aussi `User` ou `Redacteur` conserve les deux espaces. La navigation de chaque espace reste distincte ; le menu de compte et la navigation admin permettent de basculer. Les routes, et non un cookie de mode, choisissent l'interface. Les permissions spécialisées restent inchangées. Un compte exclusivement administratif reste exclu des fonctions usager. La politique API/SignalR relit les rôles en base. React affiche le lien Administration pour les comptes mixtes via `/api/account/access`.

L'ajout d'un rôle admin à un usager conserve son historique et son rôle User. La suppression personnelle d'un compte encore administratif reste bloquée : elle ne doit pas contourner les protections des rôles privilégiés. Le retrait du rôle administratif doit être traité auparavant par une personne autorisée.

## Création de comptes — #78

`/Admin/Users/new` est accessible à `SuperAdmin` et `AdminUtilisateur`. Ce dernier ne peut créer que le rôle `User` ; `GestionnaireAdministrateur` conserve la gestion de rôles existants mais ne crée pas de compte. SuperAdmin choisit un ou plusieurs rôles, y compris Redacteur. Un rôle User/Redacteur donne l'espace personnel et les dix crédits initiaux ; un compte purement administratif ne reçoit pas de crédits.

Le formulaire reprend les champs du modèle de compte existant et un mot de passe initial choisi par l'admin, à transmettre hors de l'application par un canal sûr. Aucun courriel automatique et aucune attestation de consentement de l'usager ne sont créés à sa place. La session du créateur reste ouverte. Création Identity, rôles, préférences, crédits et journal sont atomiques. Les rôles autorisés sont relus en base dans la transaction ; la liste affichée par le navigateur n'est jamais une autorisation. Le journal ne garde que les rôles attribués, jamais les mots de passe.

Les champs date de naissance, fuseau horaire, objectif de sommeil et objectif personnel sont affichés et exigés seulement si `User` ou `Redacteur` est sélectionné. Pour un compte exclusivement administratif, ils sont masqués et désactivés ; le serveur ignore aussi toute valeur envoyée pour ces champs et stocke `NULL`. La langue reste disponible pour tous les comptes. L’inscription publique conserve ses validations obligatoires.

Si un rôle personnel est ajouté plus tard à un admin sans profil, ses pages usager le dirigent vers la complétion du profil ; les API usager répondent `403` avec le code `profile_incomplete` et l’adresse du formulaire. Son administration et la sécurité de son compte restent accessibles. Après sauvegarde du profil, le suivi du sommeil devient accessible.

La migration `ProfilPersonnelFacultatifAdmin` rend ces quatre colonnes facultatives sans effacer les profils existants. Son retour arrière est refusé tant que des profils incomplets existent, pour éviter d’inventer des données personnelles.

### Recherche et filtres immédiats (#78)

La liste des comptes combine courriel, rôle et statut avant la pagination. Un compte cumulant plusieurs rôles apparaît dans chaque filtre correspondant. La recherche par courriel attend le bouton Rechercher ou Entrée ; les sélections de rôle/statut sont immédiates. Le journal utilise le même comportement pour ses filtres existants. Les paramètres restent dans l’URL, la pagination les conserve, et les réponses obsolètes sont annulées. Le formulaire classique reste disponible sans JavaScript ou en cas d’erreur réseau.

### Journal des actions (#78)

Les succès sont tracés pour les connexions (mot de passe, 2FA, récupération), déconnexions, créations/modifications/suppressions de contenu, soumissions et décisions éditoriales, achats confirmés, génération de PDF, accès au PDF et envois de rapport réussis. Les changements métier et leur trace sont atomiques dans la base ; l’envoi SMTP reste une opération externe (une interruption entre envoi et trace peut laisser un envoi non tracé). Un accès au PDF atteste la remise du fichier au contrôleur, pas son enregistrement sur le disque du destinataire.

Le journal ne copie ni mots de passe, ni codes 2FA, ni corps d’article, ni scores/recommandations de sommeil, ni adresse IP. Les catégories et les permissions de consultation existantes restent appliquées : journal complet pour SuperAdmin/GestionnaireAdministrateur, gestion des utilisateurs pour AdminUtilisateur. La journalisation ne reconstitue pas les actions antérieures à son activation.

### Statistiques par période (#78)

La vue d’ensemble conserve les totaux historiques et ajoute une sélection de dates UTC, regroupée par jour, semaine (lundi), mois ou année. La plage est limitée à 3661 jours, ou 367 jours en mode quotidien. Le graphique permet de choisir l’indicateur ; son tableau reste disponible sans Chart.js et se consulte au clavier sur petit écran.

- Inscriptions : date de création des comptes encore présents. La suppression d’un compte retire aussi cette inscription des agrégats.
- Rapports terminés : seuls les rapports avec un PDF sont comptés, à la date de demande du rapport (la date de fin de génération n’était pas stockée).
- Crédits vendus : transactions Purchase confirmées, jamais les crédits gratuits ni les commandes en attente.
- Comptes actifs : comptes authentifiés distincts ayant effectué un GET réussi sur une page MVC ou une API, administrateurs compris. Les fichiers statiques, requêtes anonymes et échecs sont exclus. Un compte n’est compté qu’une fois par période ; le total de la sélection n’est pas la somme des jours. Les jours sont exportables avec les données personnelles et supprimés en cascade avec le compte.
- Consultations d’articles : GET réussis sur les détails d’articles publiés, y compris visiteurs anonymes et rechargements. Ce ne sont pas des visiteurs uniques ; les robots ne sont pas distingués. Les dix articles les plus consultés apparaissent dans la sélection. Les compteurs anonymes subsistent après suppression d’un article.

La migration `StatistiquesActiviteQuotidienne` crée les tables dédiées. La première collecte mémorise sa date d’activation ; les cellules antérieures affichent « — », et les périodes recoupant cette date sont partielles. Aucune reconstitution des visites passées. Une panne de collecte est journalisée techniquement et peut créer un sous-comptage : elle ne bloque pas la consultation du site. Le suivi ne stocke aucune IP ni association entre un lecteur et un article.

### Ajustements après les essais manuels (#78)

Les accès rapides sont placés en haut de la vue d’ensemble ; le raccourci des comptes suspendus ouvre directement le filtre correspondant. Le journal se filtre immédiatement par catégorie, action et dates UTC inclusives. Sur le journal comme sur les comptes, la saisie du courriel ne lance plus de requête : il faut utiliser Rechercher ou Entrée. Un changement de filtre conserve la dernière recherche validée et préserve le texte encore en cours de saisie. Le bouton de filtrage des statistiques est masqué lorsque JavaScript fonctionne, mais reste disponible sans JavaScript ou après une erreur réseau.

Jeu de données manuel ponctuel, depuis la racine du dépôt :

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project backend-dotnet/sleeptracker/sleeptracker -- --seed-manual-test-data
```

La commande initialise les données et quitte sans ouvrir de port HTTP. Elle refuse de fonctionner hors développement. Elle crée 36 comptes `test-001@sleeptracker.example` à `test-036@sleeptracker.example`, mot de passe de démonstration `SleepTracker123!`, sans privilèges administratifs. Les multiples de 3 sont aussi rédacteurs ; les multiples de 9 sont désactivés, les autres multiples de 6 sont suspendus. Les douze premiers comptes ont 30 nuits et habitudes, avec scores recalculés. Le jeu ajoute aussi 24 articles (6 de chaque état), 18 produits, 36 transactions d’achat fictives et 108 traces d’audit clairement identifiées. Aucun paiement, courriel ou appel IA n’est déclenché ; aucun faux fichier PDF n’est ajouté. Les statistiques signalent la présence de ce jeu fictif.

La réexécution n’écrase ni comptes existants, ni mots de passe, ni modifications manuelles et ne duplique pas ces données. Les comptes sont identifiés par le préfixe `manual78-`, les achats par `manual78:achat:` et les articles par `demonstration-manuelle-78-`.

### Historique fictif réparti sur six mois (#78)

Pour enrichir les graphiques avec des périodes variées :

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project backend-dotnet/sleeptracker/sleeptracker -- --seed-manual-history
```

Cette commande explicite initialise le jeu manuel puis répartit ses inscriptions et achats dans le temps. Elle étend les nuits et habitudes des douze premiers comptes sur 180 jours (avec des jours manquants), simule des saisies le jour même ou avec quelques jours de retard, recalcule les scores et ajoute un historique de comptes actifs et de consultations des seuls articles de démonstration. Elle génère aussi 13 PDF réels pour `test-001@sleeptracker.example`, répartis sur six mois, avec le rédacteur de démonstration intégré (sans Ollama, courriel ou paiement). La génération consomme les crédits fictifs de ce compte.

L’ancre historique est persistée dans `SiteActivityCollections` sous l’identifiant 78 ; elle est distincte de la date de collecte réelle (identifiant 1), qui n’est pas antidatée. Les statistiques incluent cet historique synthétique et le bandeau de démonstration reste affiché. Les nouveaux points n’écrasent pas les journées d’activité ou les consultations déjà présentes. Les changements de dates de compte, achat et saisie sont limités aux identifiants et marqueurs du jeu manuel. Les comptes ordinaires restent inchangés. Les réexécutions ne dupliquent pas les nuits, visites ou rapports.

Pour voir le résultat, sélectionner les six derniers mois, regroupement « Mois » ou « Semaine », puis comparer les cinq indicateurs. Les comptes 001 à 012 disposent également d’un historique de sommeil étendu ; le compte 001 dispose des rapports PDF.

### Jeu quotidien du 2 novembre au 1er décembre 2026 (#78)

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project backend-dotnet/sleeptracker/sleeptracker -- --seed-manual-daily
```

Ajoute, sans remplacer le jeu existant, 120 comptes de test répartis sur 30 jours : entre 2 et 6 inscriptions, achats fictifs et PDF terminés par jour. Les comptes portent le préfixe `manual78-daily-` et les courriels `test-jour-AAAAMMJJ-NN@sleeptracker.example`, avec le même mot de passe de démonstration. Chaque compte possède sept nuits et habitudes saisies rétrospectivement, puis un rapport réel produit par le rédacteur de démonstration sans appel IA. Une série dédiée de consultations d’article et des journées d’activité complètent les cinq indicateurs. Les chiffres varient d’un jour à l’autre.

Le jeu est réservé au développement et réexécutable sans doublons. Il n’altère pas les comptes ordinaires, les compteurs existants ou les mots de passe. La date de collecte synthétique porte l’identifiant 79 ; l’activation réelle reste indépendante. Les achats n’entraînent aucun paiement réel. Sélectionner `from=2026-11-02&to=2026-12-01&period=Day` dans la vue d’ensemble pour voir les séries quotidiennes.

### Recherche dans les articles et le matériel (#78)

« Gérer les articles » propose une recherche par titre ou slug, combinée à un état (brouillon, soumis, publié, refusé ou planifié) et un type. Les publications futures sont distinguées des articles déjà publiés. « Gérer le matériel » combine une recherche par nom de produit et une catégorie. Les filtres sont exécutés côté serveur et restent dans l’URL. La recherche attend Rechercher ou Entrée ; les sélections s’appliquent immédiatement sans valider un texte encore en cours de saisie. Les contrôles et l’action Effacer les filtres restent disponibles si aucun résultat ne correspond. Les autorisations d’administration sont inchangées.

Le journal d’audit présente la recherche sur une ligne au-dessus des filtres. Son filtre de rôle (dont Rédacteur) porte sur le rôle **actuel** de l’auteur ou du compte concerné ; il ne reconstitue pas les rôles historiques et ne modifie pas les catégories autorisées. Les recherches attendent toujours Rechercher ou Entrée ; le rôle est appliqué immédiatement et conservé dans la pagination.

Les candidatures de rédacteurs disposent d’une recherche par courriel (Rechercher ou Entrée) et d’un filtre immédiat par statut : en attente, acceptée ou refusée. Ces critères sont combinés avant pagination, conservés dans les liens de pages et restent accessibles lorsque le résultat est vide.

## Harmonisation des compteurs — #83

Les totaux de l’accueil et les graphiques utilisent les mêmes définitions : comptes encore conservés (tous statuts et rôles), rapports terminés avec PDF enregistré, crédits issus de transactions Purchase confirmées (y compris anonymisées). Les totaux de l’accueil restent sur toute la base, les graphiques sur les dates sélectionnées ; ils ne doivent coïncider que si la sélection couvre toutes les données. Les données de démonstration restent incluses et signalées.

Le compteur des articles publiés exige aussi une date de publication non nulle et atteinte en UTC, selon TimeProvider, comme le catalogue public. Un article planifié pour plus tard n’est pas encore compté comme publié.

## Statistiques autorisées par rôle — #83

| Rôle | Comptes inscrits et actifs | Rapports terminés | Crédits vendus | Consultations et classement des articles |
|---|---|---|---|---|
| SuperAdmin | Oui | Oui | Oui | Oui |
| AdminUtilisateur | Oui | Oui | Non | Non |
| GestionnaireAdministrateur | Oui | Non | Non | Non |
| AdminArticle | Non | Non | Non | Oui |
| AdminMateriel | Non | Non | Non | Non |

Les rôles se cumulent. AdminMateriel conserve son compteur de catalogue et ses accès opérationnels ; aucune série temporelle de clics affiliés n’est inventée. Les comptes actifs restent définis sur tous les comptes conservés, y compris administratifs, et non comme un sous-ensemble attribué à un administrateur.

Les services publics exigent l’identifiant d’un administrateur actif et relisent ses rôles en base. Les totaux et points non autorisés valent `null` (jamais zéro), les classements interdits sont vides et le navigateur ne reçoit que les séries permises. Les méthodes internes de calcul complet servent aux tests et ne sont plus accessibles par l’interface du service d’accueil. Les contrôleurs ne peuvent plus basculer vers les statistiques complètes lorsqu’un identifiant est absent.

## Comparaison des périodes — #83

La vue d’ensemble compare automatiquement la sélection à la période immédiatement précédente de même nombre de jours inclusifs, indépendamment du regroupement du graphique. Exemple : du 27 au 28 novembre est comparé au 25–26 novembre. Les dates sont affichées en UTC. À la limite inférieure du calendrier, aucune période précédente tronquée n’est créée.

Les lignes sont limitées aux indicateurs autorisés par rôle. Les totaux, écarts absolus et pourcentages sont calculés dans le backend ; les comptes actifs sont distincts sur chaque période entière, jamais additionnés à partir des jours. Un pourcentage est arrondi à une décimale et absent si la valeur précédente est zéro, y compris si les deux totaux sont nuls. L’écart absolu reste disponible lorsque les deux périodes sont complètes.

Une sélection incluant aujourd’hui est incomplète : ses totaux provisoires sont montrés, mais aucun écart n’est présenté comme une évolution comparable. Pour l’activité et les vues d’articles, la collecte doit avoir commencé au plus tard au début UTC de chaque période. Une période antérieure à toute collecte est indisponible ; une période partiellement collectée garde son total observé avec un avertissement. Aucune évolution n’est calculée sur ces périodes incomplètes.

Les définitions et limites historiques restent celles des indicateurs existants : suppressions de comptes et rapports pouvant modifier les totaux conservés, données de démonstration incluses et signalées, absence de garantie d’instantané transactionnel entre lectures concurrentes.

### Aide à la création et langue de validation (#87)

Les formulaires de création des comptes, articles et produits partagent une validation immédiate localisée en français, anglais et espagnol. Un résumé cliquable des erreurs ramène au champ concerné ; les champs limités en longueur affichent un compteur de caractères. Les erreurs retournées par le serveur restent affichées tant que leur valeur n’a pas changé, notamment pour les doublons.

La saisie vérifie aussi le texte sans HTML des articles, les URL HTTP(S), les limites numériques et la politique de mot de passe existante. Les services conservent la validation finale et les contrôles d’autorisation, même sans JavaScript. La langue d’un nouveau compte doit être `fr`, `en` ou `es` ; une valeur inconnue est refusée avec une erreur traduite. Les champs personnels restent désactivés pour un compte exclusivement administratif.

Vérification : tests HTTP des refus d’un corps HTML et d’une langue inconnue dans les trois cultures, sans création de données invalides ; contrôle dans le navigateur du résumé des champs requis et des compteurs.

Les erreurs de création sont placées immédiatement sous chaque champ, avant les compteurs et les conseils. Les champs obligatoires ont un message propre à leur fonction (titre d’article, catégorie de produit, adresse du compte, etc.), traduit en FR/EN/ES côté navigateur et côté serveur. Les rôles non autorisés sont refusés avant de valider les champs du compte.

### Repères du journal d’audit (#87)

Les actions portent un libellé coloré déduit de leur type : bleu pour l’activité courante (connexion, consultation ou téléchargement de rapport), vert pour les créations/modifications ordinaires, ambre pour les actions sensibles (droits, statut, publication, crédits, export ou envoi de données), rouge pour les suppressions de compte, article ou matériel. Une légende explique ce classement en FR/EN/ES ; le libellé reste visible sans couleur et les teintes s’adaptent au thème. Les catégories restent neutres pour ne pas concurrencer ce repère. Une action inconnue est « Non classé ».

Ce classement décrit la portée de l’action, pas sa réussite, sa gravité technique ou un incident de sécurité. Aucun niveau de log n’est ajouté en base et les restrictions d’accès restent inchangées.

Le filtre « Type d’événement » reprend ces quatre classes. Il se combine avec les dates, la catégorie, l’action, le rôle et la recherche, avant le calcul du total et la pagination SQL. Son choix est conservé dans les liens de pagination et en cas d’erreur de date. Les changements de sélection actualisent immédiatement la liste ; une importance inconnue dans l’URL est refusée.

La liste du journal présente le type d’événement dans sa propre colonne, distincte de l’action. Les filtres ont des libellés visibles et une grille stable (une colonne sur mobile, deux sur ordinateur). « Effacer les filtres » garde une place réservée près du total, désactivée sans filtre actif, pour éviter de comprimer les menus.
