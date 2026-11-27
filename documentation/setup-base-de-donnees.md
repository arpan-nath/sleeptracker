# Base de données locale (SQL Server dans Docker)

Chaque développeur a sa propre base SQL Server, dans un conteneur Docker sur son poste. Une migration lancée depuis une branche ne modifie plus que sa propre base, et non celle de toute l'équipe.

Aucun mot de passe, aucune adresse de serveur dans le dépôt :

| Quoi | Où | Versionné ? |
|---|---|---|
| Mot de passe du compte `sa` du conteneur | `.env` à la racine du dépôt | Non (ignoré par `.gitignore`) |
| Modèle du fichier `.env` | `.env.example` | Oui, sans vrai mot de passe |
| Chaîne de connexion de l'app | `dotnet user-secrets`, hors du dépôt | Non |
| Définition du conteneur | `docker-compose.yml` | Oui |

## Prérequis

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (ou Docker Engine avec Compose v2), démarré.
- SDK .NET 10.
- Environ 2,5 Go libres pour l'image SQL Server 2022, et 2 Go de mémoire pour le conteneur.
- Mac Apple Silicon (M1 et suivants) : l'image n'existe qu'en `linux/amd64`. Dans Docker Desktop, vérifier que **Settings › General › Use Rosetta for x86_64/amd64 emulation on Apple Silicon** est coché. Le premier démarrage est plus lent qu'ailleurs, c'est normal.

## 1. Choisir le mot de passe du conteneur (`.env`)

Depuis la racine du dépôt :

```bash
cp .env.example .env
```

Ouvrir `.env` et remplacer la valeur d'exemple de `SQLSERVER_PASSWORD` par un mot de passe à soi :

- au moins 8 caractères, avec au moins 3 de ces 4 types : majuscules, minuscules, chiffres, symboles (sinon SQL Server refuse de démarrer) ;
- s'en tenir aux lettres, aux chiffres et à des symboles simples comme `!`, `@`, `-`, `_`, `.` : `$` est interprété par Docker Compose, et `;`, `'`, `"` cassent la chaîne de connexion.

Ce mot de passe ne sert que sur ce poste. Ne jamais le committer ni le partager.

## 2. Démarrer SQL Server

Depuis la racine du dépôt (là où se trouve `docker-compose.yml`) :

```bash
docker compose up -d
```

Le premier lancement télécharge l'image (plusieurs minutes). Pour savoir quand la base est prête :

```bash
docker compose logs -f sqlserver
```

Attendre la ligne `SQL Server is now ready for client connections`, puis quitter avec `Ctrl+C` (le conteneur continue de tourner). `docker compose ps` doit montrer `sleeptracker-sql` avec le statut `Up`.

La même commande démarre aussi `sleeptracker-mailpit`, le serveur de courriel de test : voir [setup-courriel.md](setup-courriel.md).

Les données sont gardées dans le volume Docker `sleeptracker-sql-data` : elles survivent à un arrêt ou à un redémarrage du conteneur.

## 3. Donner la chaîne de connexion à l'app (`dotnet user-secrets`)

Depuis `backend-dotnet/sleeptracker/`, en remplaçant `VOTRE_MOT_DE_PASSE` par le mot de passe mis dans `.env` :

```bash
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' 'Server=localhost,1433;Database=SleepTracker;User Id=sa;Password=VOTRE_MOT_DE_PASSE;TrustServerCertificate=True;' --project sleeptracker
```

- Garder les guillemets simples : avec des guillemets doubles, zsh (terminal par défaut sur Mac) interprète le `!`. La commande est la même dans PowerShell.
- Pas besoin de `dotnet user-secrets init` : l'identifiant (`UserSecretsId`) est déjà dans `sleeptracker.csproj`.
- Le secret est rangé hors du dépôt, dans `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json` (macOS, Linux) ou `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json` (Windows).
- Les user-secrets ne sont lus qu'en environnement `Development`, celui des profils `http` et `https` de `launchSettings.json` (donc de `dotnet run`, Rider et Visual Studio).

Vérifier avec `dotnet user-secrets list --project sleeptracker` (la commande affiche le mot de passe en clair).

## 4. Lancer l'app

Depuis `backend-dotnet/sleeptracker/` :

```bash
dotnet run --project sleeptracker
```

Au démarrage en `Development`, `DatabaseSeeder` (`Data/Seed/DatabaseSeeder.cs`) crée la base `SleepTracker`, applique les migrations, puis ajoute les rôles et le compte de démonstration `demo@sleeptracker.local` (mot de passe dans le seeder). Pas besoin de lancer `dotnet ef database update`.

## Au quotidien

| Besoin | Commande (racine du dépôt) |
|---|---|
| Arrêter SQL Server (garde les données) | `docker compose stop` |
| Le redémarrer | `docker compose start` |
| Repartir d'une base vide | `docker compose down -v`, puis `docker compose up -d` et relancer l'app |

`docker compose down -v` supprime le volume : toutes les données locales sont perdues. Les migrations et le seed recréent la base au lancement suivant de l'app.

Créer une migration (outil `dotnet-ef` requis : `dotnet tool install --global dotnet-ef`), depuis `backend-dotnet/sleeptracker/` :

```bash
dotnet ef migrations add NomDeLaMigration --project sleeptracker
```

Elle est appliquée à sa propre base au lancement suivant de l'app. Les autres la reçoivent avec le code, après le merge.

`dotnet ef` utilise `Data/DesignTimeDbContextFactory.cs` (chaîne lue dans les user-secrets ou les variables d'environnement) : il ne démarre pas l'app. Hors développement, les migrations passent par un bundle construit par la CI : voir [deploiement.md](deploiement.md).

## Changer de mot de passe

SQL Server n'applique `SQLSERVER_PASSWORD` qu'à la toute première création du volume. Modifier `.env` ensuite ne change rien. Pour changer de mot de passe :

1. modifier `.env` ;
2. `docker compose down -v` (efface la base locale), puis `docker compose up -d` ;
3. refaire l'étape 3 avec le nouveau mot de passe.

## Dépannage

| Symptôme | Cause et solution |
|---|---|
| `Chaîne de connexion 'DefaultConnection' introuvable` au lancement | L'étape 3 n'est pas faite, ou l'app ne tourne pas en `Development`. Vérifier avec `dotnet user-secrets list --project sleeptracker`. |
| `Login failed for user 'sa'` | Le mot de passe des user-secrets n'est pas celui du conteneur. Refaire l'étape 3, ou voir « Changer de mot de passe » si `.env` a été modifié après le premier démarrage. |
| Le conteneur s'arrête juste après `docker compose up -d` | Mot de passe trop simple : `docker compose logs sqlserver` affiche `Unable to set system administrator password`. Corriger `.env`, puis `docker compose down -v` et `docker compose up -d`. |
| `A network-related or instance-specific error` | Le conteneur n'est pas démarré ou pas encore prêt : `docker compose ps`, puis attendre la ligne « ready » dans les logs. |
| `port is already allocated` sur 1433 | Un autre SQL Server tourne déjà sur le poste. L'arrêter avant `docker compose up -d`. |
| Avertissement `platform (linux/amd64) does not match` sur Mac | Normal sur Apple Silicon. Vérifier que Rosetta est activé (voir Prérequis). |
