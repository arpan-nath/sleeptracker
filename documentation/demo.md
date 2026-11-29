# Procédure de démonstration

Parcours d’environ 15 minutes qui montre l’évolution demandée par le cahier des charges : MVC/Razor, SignalR, Web API/Swagger, React, puis IdentityServer/JWT. Il ne couvre que ce qui est fusionné dans `main`.

## Préparation (avant la démo)

1. `docker compose up -d` à la racine (SQL Server et Mailpit), puis attendre que SQL Server soit prêt (`docker compose logs -f sqlserver`).
2. Depuis `backend-dotnet/sleeptracker/` : `dotnet run --project sleeptracker` (<http://localhost:5175>). Le compte de démonstration est créé au premier lancement, avec 10 crédits mais sans aucune nuit : saisir une dizaine de nuits récentes dans `/Tracking` avant la démo (tableau de bord, régularité et rapports en ont besoin).
3. Depuis `frontend-react/` : `npm run dev` (<http://localhost:5173/app/>).
4. Optionnel, pour repartir de données propres : `docker compose down -v`, puis `docker compose up -d`, puis relancer l’app. Le seed recrée tout.
5. Ouvrir deux fenêtres de navigateur côte à côte et garder le compte de démonstration sous la main : `demo@sleeptracker.local`, mot de passe dans `Data/Seed/DatabaseSeeder.cs`.

## Déroulé

| # | Étape | Où | À montrer |
|---|---|---|---|
| 1 | Accueil, langue et thème | <http://localhost:5175> | Sélecteur FR / EN / ES, mode clair / sombre, articles et matériel accessibles sans compte |
| 2 | Connexion | `/Identity/Account/Login` | Compte de démonstration, puis arrivée sur le tableau de bord |
| 3 | Tableau de bord Razor | `/Dashboard` | Score de Sommeil et sa décomposition (Durée 40, Qualité 30, Régularité 30), périodes 7 / 30 / 90 jours, graphiques avec leur tableau de données accessible, mention « jamais un diagnostic médical » |
| 4 | Saisie d’une nuit et temps réel | Fenêtre A : `/Dashboard` ; fenêtre B : `/Tracking` | Enregistrer ou modifier une nuit dans B : tout le tableau de bord de A (score, moyennes, graphiques, historique) change sans rechargement (SignalR), avec « Score mis à jour à HH:MM ». Fonctionne aussi depuis l’état vide d’un nouveau compte |
| 5 | Habitudes | `/Tracking/Habits` | Saisie d’une journée ; Score d’Habitudes informatif |
| 6 | Règles de saisie | `/Tracking` | Date future, ou endormissement plus long que la nuit : messages localisés sous le champ |
| 6b | Rapport premium | `/Reports` | Période rapide « 30 jours », « Générer le rapport » : le rapport apparaît en quelques secondes, le solde passe de 10 à 9 crédits ; décomposition, score par nuit, recommandations (texte de démonstration tant qu’aucune IA n’est choisie), PDF à télécharger ; « Envoyer par courriel » : le courriel arrive dans Mailpit (<http://localhost:8025>) avec le PDF, si le SMTP pointe sur Mailpit ([setup-courriel.md](setup-courriel.md)) |
| 7 | Client React | <http://localhost:5173/app/> | Connexion par IdentityServer (authorization code + PKCE) avec retour automatique ; mêmes chiffres que `/Dashboard` ; temps réel par SignalR avec le jeton |
| 8 | API et Swagger | <http://localhost:5175/swagger> | Endpoints `/api`, codes d’erreur documentés (400, 401, 403, 404, 409, 422) |
| 9 | Sécurité de l’API | Terminal : `curl -i http://localhost:5175/api/dashboard` | 401 en ProblemDetails sans jeton ; le cookie seul ne suffit pas |
| 10 | Courriel de test | Terminal : `dotnet test --filter "FullyQualifiedName~Mailpit"`, puis <http://localhost:8025> | Envoi réel par MailKit, avec une pièce jointe PDF |
| 11 | Qualité | Terminal : `dotnet test` ; pipeline GitLab | Plus de 450 tests (score, validation, API, authentification, architecture) ; CI avec SAST, détection de secrets et bundle de migrations |
| 12 | Déploiement | `docker build -t sleeptracker backend-dotnet/sleeptracker`, puis `curl http://localhost:8080/health` | Image configurée seulement par variables d’environnement, sonde `/health` (voir [deploiement.md](deploiement.md)) |

## Points à dire

- Le score est calculé en C#, de façon déterministe (mêmes entrées, même score) ; l’IA ne le calcule jamais. Un rapport ne débite son crédit que s’il est généré.
- Les seuils du barème v0 sont des décisions d’équipe, configurables sans toucher au code ([scoring/hypotheses-v0.md](scoring/hypotheses-v0.md)).
- Une seule base de règles métier : Razor, l’API et React passent par les mêmes services.
- Aucun secret dans le dépôt : user-secrets en local, variables d’environnement en déploiement.

## En cas de problème

| Symptôme | Solution |
|---|---|
| `Chaîne de connexion 'DefaultConnection' introuvable` | Étape 2 de [setup-base-de-donnees.md](setup-base-de-donnees.md) |
| Le client React boucle vers la connexion | L’app ASP.NET doit tourner sur le port 5175 ; ouvrir le client par `localhost:5173` ou `127.0.0.1:5173` (origines autorisées) |
| Pas de mise à jour en direct | Recharger la page ; vérifier que les deux fenêtres utilisent le même compte |
| Erreur de licence Duende dans la console | Normal sans licence en développement (voir [authentification.md](authentification.md)) |
