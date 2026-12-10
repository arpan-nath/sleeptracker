# SleepTracker

SleepTracker (nom d’interface **SleepTrack**) est une application web de suivi du sommeil développée en équipe dans le cadre d’un projet de session en Techniques de l’informatique au Collège de Rosemont. Le dépôt d’origine est hébergé sur le GitLab de l’école ; cette copie publique sur GitHub en conserve l’historique des commits et des branches.

> *SleepTracker is a team-built sleep-tracking web app (ASP.NET Core, React, SQL Server) from Collège de Rosemont, Techniques de l’informatique.*

L’application permet à un utilisateur de consigner ses données de sommeil et certaines habitudes de vie, de consulter son historique, d’obtenir un score de sommeil, de visualiser des tendances et de générer des rapports détaillés.

Le projet comprend également un système de crédits, une section d’articles, une section de matériel lié au sommeil, plusieurs rôles administratifs et des fonctionnalités de journalisation.

---

## Fonctionnalités

- **Suivi du sommeil et des habitudes** : saisie des nuits (dont une saisie express « comme hier »), enregistrement d’habitudes de vie, historique.
- **Score de sommeil et tableau de bord** : Score de Sommeil selon un barème documenté ([barème v0](documentation/scoring/hypotheses-v0.md)), tendances, série de saisie et défis de régularité, expériences personnelles (comparaison avant / pendant).
- **Rapports** : rapports détaillés générés en arrière-plan et exportés en PDF (QuestPDF), avec aperçu et envoi par courriel ; liens entre habitudes et score et recommandations formulés par une IA locale (Ollama), avec texte de repli sans IA.
- **Crédits et paiements** : achat de crédits via Stripe (mode test) pour les rapports premium, parrainage.
- **Contenu** : articles (rédigés par des rédacteurs vérifiés, sur candidature) et matériel lié au sommeil.
- **Compte** : profil, mot de passe, double authentification, export et suppression des données ; interface en français, anglais et espagnol.
- **Administration** : gestion des utilisateurs, des rôles administratifs, du contenu, journal d’audit et synthèse IA.
- **Assistance** : demandes de support en temps réel (SignalR), aussi dans une app mobile Expo / React Native.
- **Deux interfaces web** sur le même backend : pages Razor (ASP.NET Core MVC) et client React.

## Objectifs du projet

SleepTracker vise à permettre à un utilisateur de :

- suivre ses périodes de sommeil;
- enregistrer certaines habitudes de vie;
- consulter son historique;
- obtenir un Sleep Score;
- visualiser des tendances;
- générer des rapports;
- recevoir des recommandations générées à partir de résultats déjà calculés;
- télécharger ou recevoir des rapports;
- acheter et utiliser des crédits;
- consulter des articles;
- consulter du matériel lié au sommeil;
- interagir avec les articles et le matériel;
- gérer ses préférences personnelles.

Le projet comprend également plusieurs fonctionnalités administratives pour la gestion des utilisateurs, du contenu et des rôles.

---

# Technologies

## Frontend

- React
- TypeScript
- Vite
- React Native / Expo (app mobile, `mobile-expo/`)

## Backend

- C#
- .NET 10
- ASP.NET Core
- ASP.NET Core MVC
- ASP.NET Core Web API
- Entity Framework Core
- ASP.NET Core Identity
- SignalR
- Swagger / OpenAPI

## Base de données

- SQL Server

## Authentification et autorisation

- ASP.NET Core Identity
- Duende IdentityServer
- JWT
- rôles Identity

## Services externes

- SMTP pour l’envoi de courriels (MailKit ; Mailpit en local) : en place;
- Stripe pour les paiements (mode test) : en place;
- génération de PDF (QuestPDF) pour les rapports : en place;
- IA locale pour les rapports et la synthèse administrative : modèle `qwen3:8b` servi par Ollama sur le poste (voir [rapports.md](documentation/rapports.md)) ; texte de démonstration quand l’IA n’est pas configurée.

---

# Structure du dépôt

```text
project_sleeptracker/
├── backend-dotnet/sleeptracker/       solution .NET 10 (sleeptracker.slnx)
│   ├── sleeptracker/                  app ASP.NET Core : MVC/Razor, Web API, SignalR, IdentityServer
│   ├── sleeptracker.Tests/            tests xUnit (unitaires, intégration, architecture)
│   └── Dockerfile                     image de déploiement
├── frontend-react/                    client React complet (Vite, servi sous /app/)
├── mobile-expo/                       app mobile React Native / Expo (demandes d’assistance)
├── deploy/                            déploiement sur un VPS : Docker Compose, Caddy, script et job GitLab CI
├── documentation/                     cahier des charges, UML, maquettes, templates HTML et guides
├── docker-compose.yml                 SQL Server et Mailpit pour le développement
├── .gitlab-ci.yml                     build et tests .NET, lint et build React, SAST, secrets, bundle de migrations
├── CLAUDE.md / AGENTS.md              règles communes de l'équipe (code, UI, Git)
└── README.md
```

L’organisation du code et ses règles sont décrites dans [documentation/architecture.md](documentation/architecture.md).

---

# Démarrer en local

Prérequis : [Docker Desktop](https://www.docker.com/products/docker-desktop/), le SDK .NET 10 et, pour le client React, Node.js 20.19+ ou 22.12+.

1. **Base de données et courriel** : depuis la racine, `cp .env.example .env`, choisir un mot de passe dans `.env`, puis `docker compose up -d`. Voir [setup-base-de-donnees.md](documentation/setup-base-de-donnees.md).
2. **Chaîne de connexion** : depuis `backend-dotnet/sleeptracker/`,
   `dotnet user-secrets set 'ConnectionStrings:DefaultConnection' 'Server=localhost,1433;Database=SleepTracker;User Id=sa;Password=VOTRE_MOT_DE_PASSE;TrustServerCertificate=True;' --project sleeptracker`
3. **Courriel (facultatif)** : brancher l’app sur Mailpit, voir [setup-courriel.md](documentation/setup-courriel.md).
4. **Lancer l’app** : `dotnet run --project sleeptracker`, puis ouvrir <http://localhost:5175>. Au premier lancement, la base est créée et migrée, et le compte de démonstration `demo@sleeptracker.local` est ajouté (mot de passe dans `Data/Seed/DatabaseSeeder.cs`).
5. **Client React (facultatif)** : depuis `frontend-react/`, `npm install` puis `npm run dev`, et ouvrir <http://localhost:5173/app/>. Voir [frontend-react/README.md](frontend-react/README.md).
   Les deux interfaces sont autonomes sur le même backend : Razor sur <http://localhost:5175> (fonctionne sans Vite), React sur <http://localhost:5173/app/>. Vite ne relaie que l’API, SignalR et l’authentification : `localhost:5173/Dashboard` n’affiche donc pas la page Razor. En production, l’image Docker sert les deux sur la même origine ([deploiement.md](documentation/deploiement.md)).
   **Paiements (facultatif)** : clés Stripe de test, voir [stripe-mode-test.md](documentation/stripe-mode-test.md). **IA locale (facultatif)** : Ollama et `qwen3:8b`, voir [rapports.md](documentation/rapports.md).
6. **Tests** : depuis `backend-dotnet/sleeptracker/`, `dotnet test`. Le test d’envoi réel de courriel est ignoré si Mailpit ne tourne pas.

**Comptes administrateurs de démonstration (développement seulement)** : définir un mot de passe (règles Identity : 8 caractères minimum, majuscule, minuscule, chiffre, caractère spécial) avec
`dotnet user-secrets set 'Seed:AdminPassword' 'VOTRE_MOT_DE_PASSE' --project sleeptracker`, puis redémarrer l’app. Le même mot de passe sert à tous les comptes ci-dessous ; sans secret, aucun n’est créé, et un compte existant n’est jamais modifié. Ne jamais écrire ce mot de passe dans le dépôt.

| Compte | Rôle |
|---|---|
| `admin@sleeptracker.local` | `SuperAdmin` |
| `admin-utilisateurs@sleeptracker.local` | `AdminUtilisateur` |
| `admin-materiel@sleeptracker.local` | `AdminMateriel` |
| `admin-articles@sleeptracker.local` | `AdminArticle` |
| `gestionnaire-admins@sleeptracker.local` | `GestionnaireAdministrateur` |

Pour montrer l’application de bout en bout, suivre [documentation/demo.md](documentation/demo.md).

---

# Documentation

| Guide | Contenu |
|---|---|
| [architecture.md](documentation/architecture.md) | Organisation du projet, couches, règles (services → DTO, contrôleurs sans calcul), tests |
| [decisions.md](documentation/decisions.md) | Décisions prises (barème v0, rédacteurs vérifiés, IA pour les rapports seulement…) et décisions en attente |
| [setup-base-de-donnees.md](documentation/setup-base-de-donnees.md) | SQL Server dans Docker, user-secrets, migrations |
| [setup-courriel.md](documentation/setup-courriel.md) | Mailpit, configuration SMTP, `IEmailSender` |
| [services-et-dto.md](documentation/services-et-dto.md) | Services applicatifs, DTO, tâches en arrière-plan |
| [rapports.md](documentation/rapports.md) | Rapports premium : crédit, génération en arrière-plan, IA, PDF |
| [compte.md](documentation/compte.md) | Mon compte : profil, mot de passe, double authentification, export et suppression des données |
| [api.md](documentation/api.md) | Endpoints `/api`, erreurs ProblemDetails, Swagger |
| [authentification.md](documentation/authentification.md) | Cookie, Duende IdentityServer, jetons d’accès, client MCP |
| [deploiement.md](documentation/deploiement.md) | Image Docker (Razor et React), variables d’environnement, bundle de migrations, `/health` |
| [stripe-mode-test.md](documentation/stripe-mode-test.md) | Paiements Stripe en mode test, webhook, retours vers chaque interface |
| [synthese-ia-admin.md](documentation/synthese-ia-admin.md) | Synthèse IA de l’administration et son PDF |
| [refactoring-86.md](documentation/refactoring-86.md) | Deux interfaces autonomes (Razor et React) : avancement, correspondance des pages, problèmes connus |
| [scoring/hypotheses-v0.md](documentation/scoring/hypotheses-v0.md) | Barème v0 du Score de Sommeil |
| [demo.md](documentation/demo.md) | Procédure de démonstration |
| [frontend-react/README.md](frontend-react/README.md) | Client React : lancement, proxy de développement, structure |

Les références fonctionnelles restent le [cahier des charges](documentation/cahier-des-charges/cahier_des_charges_sleeptrack_A26.pdf), les [diagrammes UML et ER](documentation/diagramme-uml/export/), les [maquettes](documentation/wireframes/) et les [templates HTML](documentation/templates/).

---

# Travailler sur le projet

- Une issue GitLab = une branche et une Merge Request, créées depuis l’issue, vers `main`. La branche `developpement` n’existe plus depuis le 26 novembre 2026.
- Commits en français : `type : description (#numéro)`, avec les types `feature`, `fix`, `documentation`, `ci` et `chore`.
- Le pipeline (build Release et tests .NET, lint et build du client React, SAST, détection de secrets, bundle de migrations) doit être vert avant la fusion. Le job React (`frontend_build`) ne tourne que si `frontend-react/`, les `.resx`, `wwwroot/css` ou `.gitlab-ci.yml` changent.
- Aucun secret dans le dépôt : user-secrets en local, variables d’environnement en déploiement.
- Les règles d’interface (tokens, accessibilité, thème, skill impeccable) sont dans `CLAUDE.md` et `AGENTS.md`.

---

# Équipe

Projet d’équipe réalisé en Techniques de l’informatique au Collège de Rosemont, à l’origine sur le GitLab de l’école.

- Arpan Nath
- David Champagne
- Timothy Chatelier
- Marc-Hernest Pierre-Louis
- Dini Ahamada (membre du projet GitLab)
