# Espace d’administration — issue #37

## Services disponibles

`IAdminOverviewService.GetAsync(CancellationToken)` retourne `AdminOverviewDto` :

- `Registrations` : nombre de comptes actuellement conservés dans la base, tous rôles et statuts confondus. Ce n’est pas un historique des comptes supprimés.
- `GeneratedReports` : nombre de rapports enregistrés dans la base.
- `SoldCredits` : somme des montants des transactions `Purchase`, y compris les achats anonymisés après suppression du compte. Les dons et dépenses sont exclus. Les commandes en attente ou annulées ne créent pas de transaction d’achat et ne sont donc pas comptées.

Les totaux couvrent toute la période disponible, sans filtre de dates. Les requêtes sont exécutées successivement ; elles ne constituent pas un instantané transactionnel si des écritures surviennent pendant leur lecture.

## Protection

La politique `AdminAccess.Policy` (`Administration`) exige une identité authentifiée et au moins un de ces rôles : `SuperAdmin`, `GestionnaireAdministrateur`, `AdminUtilisateur`, `AdminMateriel`, `AdminArticle`.

Elle protège le contrôleur de l’accueil `/Admin`. Le header partage la même liste de rôles. Les opérations spécialisées conservent leurs autorisations plus restrictives : le recalcul des scores reste réservé à `SuperAdmin`.

## Compte administrateur de démonstration

En environnement `Development` seulement, définir `Seed:AdminPassword` via `dotnet user-secrets` dans le projet MVC, puis redémarrer l’application. Le mot de passe doit respecter les règles Identity (au moins huit caractères avec majuscule, minuscule, chiffre et caractère spécial). Ne jamais mettre sa valeur dans le dépôt.

Le seed crée `admin@sleeptracker.local` avec le rôle `SuperAdmin`. Sans secret, il ne crée rien. Un compte existant à cette adresse n’est jamais promu, et son mot de passe n’est jamais remplacé au redémarrage. Les rôles spécialisés peuvent être exercés dans les tests HTTP sans créer cinq comptes de démonstration.

## Interface et validation

`/Admin` utilise `_AdminLayout`, imbriqué dans le layout partagé, avec une navigation administrative et trois indicateurs. Les libellés existent en français, anglais et espagnol. Les pages de gestion restent hors périmètre de #37.

Les tests couvrent les totaux vides, achats anonymisés, exclusion des dons et dépenses, annulation, accès des cinq rôles via une vraie connexion Identity, redirection des visiteurs et refus des utilisateurs ordinaires, visibilité du lien Admin, ainsi que le seed limité au développement et son idempotence.

Validation locale du 27 novembre 2026 : connexion du compte de démonstration via Identity sur SQL Server, puis comparaison indépendante des trois agrégats SQL avec l’écran `/Admin` (2 comptes, 0 rapport, 30 crédits achetés dans cette base de développement). Ces valeurs sont un constat de test, jamais des valeurs affichées en dur.
