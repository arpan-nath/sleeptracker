# Décisions prises

Les choix qui ne se déduisent pas du code. Chaque décision renvoie à sa source. Les décisions encore ouvertes sont suivies dans l’issue #51, « Décisions produit en attente ».

## Produit

| Décision | Détail | Source |
|---|---|---|
| **Barème v0 du Score de Sommeil** | Les maximums viennent du cahier des charges (Durée 40, Qualité 30, Régularité 30). Les seuils, pentes et pénalités sont des décisions d’équipe, en attendant le barème du client, et se règlent dans la section `Scoring` sans toucher au code. Le Score d’Habitudes reste informatif. | [scoring/hypotheses-v0.md](scoring/hypotheses-v0.md) |
| **Date d’une nuit = date du réveil** | Une seule nuit et une seule journée d’habitudes par utilisateur et par date. | [services-et-dto.md](services-et-dto.md) |
| **Habitudes du jour D ↔ nuit datée D + 1** | Pour les liens habitudes → score et les expériences personnelles, une journée d’habitudes est associée à la nuit qui la suit (datée du réveil, le lendemain). Le score d’habitudes reste rangé avec le SleepScore de même date. Pour une expérience portant sur toute la journée, le suivi commence le lendemain du lancement et la première nuit comptée se termine le surlendemain. Les consignes du soir comptent dès le soir du lancement. | Issue #55 ; [rapports.md](rapports.md) |
| **Rédacteurs vérifiés** | Un utilisateur devient rédacteur après validation, par un admin, de sa candidature (motivation et CV en PDF). Ses articles ne sont publiés qu’après confirmation par un admin. | Décision du client, issues #41 et #42 |
| **Nouvelle candidature après un refus** | Possible 14 jours après la décision de refus, 5 candidatures au maximum par compte (refusées comprises), une seule en attente à la fois. Délai et limite configurables. | Décision du 29 novembre 2026, issue #51 ; mise en œuvre #65 ; [candidatures-redacteurs.md](candidatures-redacteurs.md) |
| **IA pour les rapports seulement** | L’IA rédige les recommandations des rapports premium à partir de chiffres déjà calculés par l’app. Elle ne calcule jamais le score et n’écrit plus d’articles (abandonné). | Cahier des charges 4.I ; issues #20 et #46 |
| **Jamais un diagnostic médical** | Le score et les rapports sont présentés comme du suivi et de l’information. | Cahier des charges 8 |
| **Crédits** | 10 crédits offerts à l’inscription ; un rapport coûte 1 crédit ; achat de 30 crédits pour 10 $ US (Stripe). | Cahier des charges 4.F ; issues #20 et #36 |

## Technique

| Décision | Détail | Source |
|---|---|---|
| **Un seul projet ASP.NET Core** | Razor, API, SignalR et IdentityServer partagent les mêmes services et DTO, sans projet Domain ni Infrastructure séparé. | Issue #29 ; [architecture.md](architecture.md) |
| **Base locale par développeur** | SQL Server dans Docker sur chaque poste : une migration ne touche que sa propre base. | Issue #25 ; [setup-base-de-donnees.md](setup-base-de-donnees.md) |
| **Migrations hors développement par bundle** | Aucune migration au démarrage hors développement : la CI construit un bundle EF, appliqué manuellement. | Issue #47 ; [deploiement.md](deploiement.md) |
| **File de tâches en mémoire** | `Channel` + `BackgroundService`. Une file persistante ne serait utile qu’avec plusieurs instances de l’app. | Issue #34 |
| **Courriel par MailKit, Mailpit en local** | Sans configuration SMTP, l’app démarre et l’envoi est désactivé. | Issue #33 ; [setup-courriel.md](setup-courriel.md) |
| **`/api` par jeton seulement** | Duende IdentityServer dans l’app ; le client React passe par authorization code + PKCE, avec le jeton en mémoire ; le cookie reste pour Razor. | Issue #45 ; [authentification.md](authentification.md) |
| **Client React sous `/app/`, même origine** | En développement, Vite relaie le reste vers l’app ASP.NET : pas de CORS. Le client réutilise les CSS et les traductions de l’app Razor. | Issue #44 ; [frontend-react/README.md](../frontend-react/README.md) |
| **Rapports : crédit débité à la fin** | Un rapport en cours réserve son crédit ; le débit (`Spend`, −1) se fait dans la même transaction que la fin du rapport. Un échec (IA, PDF) retire le rapport sans débit. `PdfPath` vide = en cours, sans champ ajouté au modèle. | Issue #20 ; [rapports.md](rapports.md) |
| **IA locale des rapports via API directe** | Ollama et `qwen3:8b` pour le premier essai sur le Mac M4 Pro de David (24 Go). Statistiques agrégées uniquement ; modèle, URL et délai configurables. Le ticket #46 remplace le périmètre MCP. La préparation historique du client `sleeptrack-mcp` reste sans usage dans cette intégration. | Décision de David du 29 novembre 2026, #46 ; [rapports.md](rapports.md) |
| **PDF avec QuestPDF (licence Community)** | Suggestion du client. Polices Inter et Fraunces intégrées (licence OFL) pour garder la typographie de l'app dans le PDF. | Cahier des charges 7 ; [rapports.md](rapports.md) |
| **Suppression du compte** | Données personnelles supprimées ; commandes, transactions et journaux d’audit gardés sans lien vers la personne. Un auteur d’articles n’est pas supprimé tant que l’équipe n’a pas décidé du sort de ses articles. | Cahier des charges 8 ; issue #32 ; [compte.md](compte.md) |
| **2FA par application d’authentification** | TOTP avec QR code généré côté serveur (QRCoder, MIT) ; 10 codes de récupération à usage unique ; pas de SMS. | Cahier des charges 4.A ; issue #50 ; [compte.md](compte.md) |
| **Branches vers `main`** | La branche `developpement` a été fusionnée dans `main` et supprimée le 26 novembre 2026 : les Merge Requests ciblent `main`. | Décision d’équipe du 26 novembre 2026 |

## En attente (issue #51)

- Articles d’un compte supprimé : réattribués, anonymisés ou supprimés (aujourd’hui, la suppression d’un auteur est refusée).
- Articles des admins : publiés directement, ou confirmés comme ceux des rédacteurs.
- Date de remise et format de la démonstration.
- Licence Duende IdentityServer pour la production (édition Community ou autre) : voir [authentification.md](authentification.md).
