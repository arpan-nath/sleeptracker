# SleepTracker

SleepTracker est une application web de suivi du sommeil développée dans le cadre d’un projet de session en Techniques de l’informatique au Cégep de Rosemont.

L’application permet à un utilisateur de consigner ses données de sommeil et certaines habitudes de vie, de consulter son historique, d’obtenir un score de sommeil, de visualiser des tendances et de générer des rapports détaillés.

Le projet comprend également un système de crédits, une section d’articles, une section de matériel lié au sommeil, plusieurs rôles administratifs et des fonctionnalités de journalisation.

---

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

## Services externes prévus

- Stripe pour les paiements;
- SMTP pour l’envoi de courriels;
- API d’intelligence artificielle;
- génération de fichiers PDF.

---

# Structure du dépôt

```text
project_sleeptracker/
├── backend-dotnet/
│   └── sleeptracker/                      # solution .NET 10 (sleeptracker.slnx)
│       ├── sleeptracker/                  # app web MVC : contrôleurs, vues, ViewModels, Program.cs
│       ├── sleeptracker.Domain/           # entités, énumérations, moteur de score (sans EF Core ni ASP.NET Core)
│       ├── sleeptracker.Infrastructure/   # DbContext, migrations, seed, services EF Core
│       └── sleeptracker.Tests/            # tests xUnit
│
├── frontend-react/
│
├── .gitignore
└── README.md
```

---

# Démarrer en local

Chaque développeur a sa propre base SQL Server dans Docker. Avant le premier `dotnet run`, suivre le guide [Base de données locale (SQL Server dans Docker)](documentation/setup-base-de-donnees.md) : fichier `.env`, `docker compose up -d`, puis chaîne de connexion dans `dotnet user-secrets`.

Dépendances entre projets : `sleeptracker` → `sleeptracker.Infrastructure` → `sleeptracker.Domain`. Domain ne dépend de rien, Infrastructure ne connaît pas le projet web.

Créer une migration, depuis `backend-dotnet/sleeptracker/` :

```bash
dotnet ef migrations add NomDeLaMigration --project sleeptracker.Infrastructure --startup-project sleeptracker
```
