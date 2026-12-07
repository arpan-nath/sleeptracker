# Déploiement : image Docker, configuration et migrations

L'app se déploie dans un conteneur configuré **uniquement par variables d'environnement**. Aucun secret n'est dans le dépôt ni dans l'image. Le choix de l'hébergeur reste à faire.

## 1. Construire l'image

Depuis la racine du dépôt :

```bash
docker build -f backend-dotnet/sleeptracker/Dockerfile -t sleeptracker .
```

Le contexte est la racine du dépôt : l'image contient aussi le client React. `backend-dotnet/sleeptracker/Dockerfile` construit le client (`frontend-react`, Node 22, `npm ci` puis `npm run build`), compile l'app avec le SDK .NET 10, puis copie les deux dans l'image `aspnet:10.0` (Ubuntu). Le fichier `Dockerfile.dockerignore` voisin limite le contexte aux sources (sans `node_modules`, `bin`, `obj` ni clés locales).

Les deux interfaces sont servies par le même conteneur, sur la même origine : les pages Razor (`/`, `/Dashboard`…) et le client React sous `/app/`. Toute adresse `/app/...`, y compris un lien direct ou un rafraîchissement, reçoit `index.html` et le routeur React choisit l'écran. Sans build React (`ReactClient__RootPath` vide ou dossier absent), seules les pages Razor sont servies. L'app tourne sous l'utilisateur non root `app`, sur le port **8080**, avec `tini` en PID 1. Une erreur de démarrage (par exemple une configuration manquante) arrête donc le conteneur avec un code d'erreur, et `docker stop` l'arrête proprement.

## 2. Appliquer les migrations (bundle)

Hors développement, l'app **n'applique aucune migration au démarrage**. Les migrations passent par un *bundle* EF : un exécutable autonome, construit par la CI, qui n'a besoin ni du SDK ni du code source.

| Étape | Où |
|---|---|
| Construction du bundle `efbundle` (linux-x64) | Job `migrations_bundle` de la CI, sur chaque MR et sur `main`. Artefact gardé 30 jours. |
| Application à la base de déploiement | Job manuel `migrate_database` sur `main`. Il apparaît seulement si la variable CI masquée `DEPLOY_DB_CONNECTION_STRING` est définie (Settings › CI/CD › Variables, cocher « Masked » et « Protected »). |

Le bundle peut aussi être lancé à la main, depuis une machine qui voit la base :

```bash
./efbundle --connection 'Server=…;Database=SleepTracker;User Id=…;Password=…;TrustServerCertificate=True;'
```

Il crée la base si elle n'existe pas, applique les migrations manquantes et affiche `No migrations were applied. The database is already up to date.` s'il n'y a rien à faire.

Ordre d'un déploiement : **migrations d'abord, puis la nouvelle image.**

Au démarrage hors développement, l'app crée seulement les rôles Identity manquants (`User`, rôles d'administration), sans lesquels l'inscription échoue. Si la base n'est pas joignable ou pas encore migrée, l'erreur est journalisée, l'app démarre quand même et `/health` répond 503. Il faut alors redémarrer l'app une fois les migrations appliquées. Les comptes et les données de démonstration ne sont jamais créés hors développement.

## 3. Lancer le conteneur

```bash
docker run -d --name sleeptracker -p 8080:8080 \
  -e 'ConnectionStrings__DefaultConnection=Server=…;Database=SleepTracker;User Id=…;Password=…;TrustServerCertificate=True;' \
  -v sleeptracker-keys:/home/app/keys \
  sleeptracker
```

En production, passer les secrets par le gestionnaire de secrets de l'hébergeur ou un fichier `--env-file` hors du dépôt, jamais en clair dans une commande partagée.

### Variables d'environnement

Les clés de configuration s'écrivent avec `__` à la place de `:` (`Smtp:Host` devient `Smtp__Host`).

| Variable | Obligatoire | Rôle |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | Oui | Base SQL Server. Sans elle, l'app refuse de démarrer avec un message clair. |
| `ASPNETCORE_ENVIRONMENT` | Non | `Production` par défaut dans l'image : pas de Swagger, pas de seed, page d'erreur générique. |
| `ASPNETCORE_HTTP_PORTS` | Non | Port d'écoute, `8080` par défaut. |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | Derrière un proxy | `true` quand un proxy (hébergeur, Nginx…) termine le HTTPS : l'app sait alors que la requête d'origine était en HTTPS (redirection, cookies sécurisés). |
| `DataProtection__KeysDirectory` | Non | Dossier des clés qui chiffrent les cookies de session et les jetons antiforgery. `/home/app/keys` par défaut dans l'image : y monter un volume persistant, sinon chaque nouveau conteneur déconnecte tout le monde. |
| `Reports__StorageDirectory` | Non | Dossier des PDF des rapports, `/home/app/reports` par défaut dans l'image : y monter un volume persistant, sinon les PDF disparaissent au redéploiement (voir [rapports.md](rapports.md)). |
| `Smtp__Host`, `Smtp__Port`, `Smtp__Security`, `Smtp__Username`, `Smtp__Password`, `Smtp__FromAddress`, `Smtp__FromName` | Non | Envoi de courriels. Sans `Smtp__Host`, l'envoi est désactivé (voir [setup-courriel.md](setup-courriel.md)). |
| `PasswordReset__PublicBaseUrl` | Pour « mot de passe oublié » | Adresse publique de l'app (ex. `https://sleeptrack.example`), base du lien de réinitialisation envoyé par courriel. Sans elle, aucun lien n'est envoyé hors développement (voir [compte.md](compte.md)). |
| `Stripe__PublicBaseUrl` | Pour l'achat de crédits | Adresse publique HTTPS de l'app, base des retours de Stripe Checkout. Sans elle, l'achat est indisponible hors développement (voir [stripe-mode-test.md](stripe-mode-test.md)). |
| `ReactClient__RootPath` | Non | Dossier du build React servi sous `/app`, `/app/react-client` dans l'image. |
| `IdentityServer__ReactOrigins__0`… | Si le client React est servi | Origines du client React : **l'adresse publique de l'app** quand l'image sert React (ex. `https://sleeptrack.example`). Sert à la connexion (`<origine>/app/callback`), à la déconnexion et aux retours Stripe des achats lancés depuis React. La valeur par défaut (`http://localhost:5173`) ne vaut qu'en développement. Voir [authentification.md](authentification.md). |
| `IdentityServer__KeyPath` | Non | Clés de signature des jetons, `/home/app/keys/identityserver` par défaut dans l'image : sur le même volume persistant que les clés de chiffrement. |
| `IdentityServer__McpClientSecret` | Non | Secret du client MCP. Sans lui, le client MCP n'existe pas. |
| `Duende__IdentityServer__LicenseKey` | En production | Licence Duende IdentityServer. Sans elle, l'app fonctionne mais journalise une erreur de licence. |
| `Scoring__…` | Non | Barème du Score de Sommeil. Les valeurs de `appsettings.json` s'appliquent par défaut ; une clé inconnue bloque le démarrage. |

Les clés des services ajoutés plus tard (paiement, IA…) suivent la même règle : une variable d'environnement, jamais une valeur dans le dépôt.

## 4. Sonde de santé

`GET /health` (sans connexion) répond :

| Code | Corps | Sens |
|---|---|---|
| 200 | `Healthy` | L'app tourne et la base répond. |
| 503 | `Unhealthy` | La base est injoignable. |

À utiliser comme sonde de disponibilité de l'hébergeur ou de l'orchestrateur. L'image ne contient pas de `HEALTHCHECK` Docker, faute de `curl` dans l'image `aspnet`.

## Vérifier en local

Avec le SQL Server de `docker-compose.yml` démarré (voir [setup-base-de-donnees.md](setup-base-de-donnees.md)) :

```bash
docker build -f backend-dotnet/sleeptracker/Dockerfile -t sleeptracker .
docker run --rm -p 8080:8080 \
  -e 'ConnectionStrings__DefaultConnection=Server=host.docker.internal,1433;Database=SleepTracker;User Id=sa;Password=VOTRE_MOT_DE_PASSE;TrustServerCertificate=True;' \
  -e IdentityServer__ReactOrigins__0=http://localhost:8080 \
  sleeptracker
curl http://localhost:8080/health
```

Razor : http://localhost:8080/ · React : http://localhost:8080/app/

`host.docker.internal` désigne le poste depuis le conteneur. Docker Desktop affiche un avertissement sur les clés non chiffrées : c'est normal en local.

## Dépannage

| Symptôme | Cause et solution |
|---|---|
| Le conteneur s'arrête aussitôt avec `Chaîne de connexion 'DefaultConnection' introuvable` | `ConnectionStrings__DefaultConnection` n'est pas définie. |
| `/health` répond 503 | Base injoignable : vérifier la chaîne de connexion et le réseau. |
| `Création des rôles impossible au démarrage` dans les journaux | Base injoignable ou migrations non appliquées : lancer le bundle, puis redémarrer l'app. |
| Les utilisateurs sont déconnectés à chaque déploiement, ou les jetons du client React deviennent invalides | Aucun volume persistant monté sur `/home/app/keys` (`DataProtection__KeysDirectory` et `IdentityServer__KeyPath`). |
| « La génération de rapports n'est pas disponible » | Aucun fournisseur d'IA n'est encore branché hors développement (issue #51) : voir [rapports.md](rapports.md). |
| Boucle de redirection ou cookies refusés derrière un proxy HTTPS | `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` manquant. |

## Candidatures et CV privés (#41)

Appliquer la migration `20261129042631_CandidaturesRedacteurs` avant de lancer cette version. Les CV en attente occupent de l'espace dans SQL Server et ses sauvegardes ; aucun répertoire public de fichiers n'est nécessaire. `WriterApplications__MaxCvSizeMb` configure leur taille maximale (5 Mio par défaut, de 1 à 100). Prévoir côté proxy la limite plus 128 Kio pour le multipart. La décision efface le PDF de la base active ; les sauvegardes suivent leur propre politique de rétention. Voir [candidatures-redacteurs.md](candidatures-redacteurs.md).

## Nouvelle candidature après un refus (#65)

Appliquer le bundle de migrations à jour, qui contient `20261130211102_CandidaturesRedacteurApresRefus`, **avant** de déployer cette version : elle remplace l'index unique sur `WriterApplications.UserId` par un index simple et un index unique filtré sur les candidatures en attente. Sans elle, une deuxième candidature après un refus est rejetée par l'ancien index (erreur 500). `WriterApplications__ReapplyDelayDays` (14 jours par défaut, de 0 à 365) et `WriterApplications__MaxApplications` (5 par défaut, de 1 à 20) se configurent comme les autres options ; une valeur hors bornes bloque le démarrage.
