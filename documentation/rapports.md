# Rapports premium

Un rapport analyse les nuits d'une période choisie et coûte 1 crédit (cahier des charges 4.F et 4.I, issue #20). Il contient :
- le Score de Sommeil moyen, la durée et la qualité moyennes ;
- la décomposition du score (durée, qualité, régularité) ;
- le score nuit par nuit ;
- un résumé et des recommandations ;
- un PDF à télécharger.

Page : `/Reports` (« Mes rapports »). Un rapport terminé peut aussi être envoyé par courriel (issue #35, voir plus bas).

## Déroulement

1. **Demande** (`IReportService.RequestAsync`) :
   - La plage est vérifiée : deux dates, la fin pas dans le futur, au plus 90 jours.
   - Il faut au moins une nuit enregistrée dans la plage.
   - Il faut au moins 1 crédit disponible. Les rapports en cours réservent leur crédit : disponible = solde − rapports en cours.
   - Un rapport déjà en cours sur la même plage est refusé, ce qui couvre le double clic et le second onglet.

   Si tout est bon, un `Report` est créé, avec `PdfPath` vide (« en cours »), et la génération est mise dans la file de tâches (`report-pdf`). Ces vérifications se font dans une transaction sérialisable.
2. **Génération** (`ReportGenerator`, en arrière-plan) :
   1. Les chiffres viennent des nuits et des `SleepScore` déjà calculés (`ReportScoresBuilder`, pur et déterministe). Ils sont enregistrés dans `Report.ScoresJson`.
   2. `IAiReportWriter` rédige le résumé et les recommandations à partir de ces chiffres seulement, enregistrés dans `Report.RecommendationsJson`.
   3. QuestPDF produit le PDF, enregistré hors de `wwwroot`.
   4. Dans une même transaction, le rapport est terminé et 1 crédit est débité : transaction `Spend`, montant −1, référence `report:{id}`.
3. **Fin** : le hub `/hubs/score` envoie `ReportUpdated` (`ready` ou `failed`) et la page se recharge. Sans SignalR, un lien « Actualiser » reste affiché.

**Le crédit n'est débité que si tout a réussi.** Si l'IA échoue, si sa réponse est invalide, si le PDF échoue ou si le solde ne suffit plus :
- le rapport en cours est retiré et son fichier supprimé ;
- l'erreur est journalisée avec l'identifiant du rapport ;
- l'utilisateur est prévenu.

Au démarrage, `PendingReportCleanup` retire les rapports restés en cours, puisque la file de tâches est en mémoire.

Le modèle `Report` du cahier des charges n'a pas changé : un `PdfPath` vide sert d'état « en cours ».

## IA : fournisseur à décider (issue #51)

Aucun fournisseur d'IA n'est encore choisi (critère : gratuit ou non, et données envoyées). En attendant :

| Environnement | Rédacteur | Effet |
|---|---|---|
| Development, Testing | `DemoAiReportWriter` | Texte déterministe rédigé à partir des chiffres, sans IA. Le rapport l'indique : « Texte de démonstration… (aucune IA configurée) ». |
| Autres (Production…) | `UnavailableAiReportWriter` | La génération est refusée avant toute réservation : bouton désactivé, message, aucun crédit utilisé. |

Pour brancher un fournisseur :
1. Écrire une classe qui implémente `IAiReportWriter`, dans `Services/Reports/Ai`.
2. L'enregistrer dans `Program.cs`, avec sa clé hors du dépôt (user-secrets ou variable d'environnement).
3. Lui donner une `Source` autre que `demo`, pour que le rapport affiche « Rédigé par l'IA à partir de vos scores ».

Règles à garder :
- **Données envoyées** : seulement `ReportScoresDto`, c'est-à-dire des moyennes, des dates, des heures, des durées et des scores. Jamais le nom, le courriel, les notes ni l'identifiant de l'utilisateur.
- **Réponse** : un JSON (`summary`, `items[]` avec `title` et `text`), validé par `ReportRecommendationsDto.IsValid()`. Une réponse invalide fait échouer le rapport, sans débit.
- **Score** : l'IA ne calcule jamais le score. Le texte est présenté comme du suivi, jamais comme un diagnostic médical.
- **Langue** : le texte est rédigé dans la langue de la demande (FR, EN ou ES) et n'est pas retraduit si l'utilisateur change ensuite de langue.

## PDF

- `QuestPdfReportRenderer` (`Services/Reports/Pdf`) est le seul endroit qui dépend de QuestPDF, et un test d'architecture le vérifie.
- **Licence** : licence Community de QuestPDF, gratuite pour les projets éducatifs et les organisations sous un seuil de revenus (voir le site de QuestPDF). Elle est déclarée dans le code.
- **Polices** : Inter et Fraunces sont intégrées à l'app (`Assets/Fonts`, licence OFL, fichiers de licence à côté). Le PDF a donc la typographie de l'app, même dans l'image Docker sans polices système.
- **Couleurs** : celles du thème clair de `wwwroot/css/variables.css`, puisqu'un PDF n'a pas de thème sombre.
- **Téléchargement** : `GET /Reports/Download/{id}`. Le service vérifie le propriétaire. Un rapport d'un autre utilisateur, en cours ou inexistant donne 404.

## Envoi par courriel (issue #35)

- Le bouton « Envoyer par courriel » apparaît seulement sur un rapport terminé, et seulement si un serveur SMTP est configuré (voir [setup-courriel.md](setup-courriel.md)). La page affiche l'adresse masquée : `a•••@exemple.com`.
- `POST /Reports/Email/{id}` met l'envoi en file (`report-email`). Le rapport d'un autre utilisateur, ou en cours, donne 404.
- `ReportMailer` envoie le courriel :
  - toujours à l'adresse du compte, jamais à une adresse saisie ;
  - avec le PDF en pièce jointe ;
  - dans la langue de la demande.
- Un échec d'envoi est journalisé avec l'identifiant du rapport, sans l'adresse. Le rapport reste téléchargeable.
- Envoyer un rapport ne coûte aucun crédit.

## Configuration

| Clé | Défaut | Rôle |
|---|---|---|
| `Reports:StorageDirectory` (`Reports__StorageDirectory`) | `App_Data/reports` dans le dossier de l'app (ignoré par git) ; `/home/app/reports` dans l'image Docker | Dossier des PDF. En conteneur, y monter un volume persistant, sinon les PDF disparaissent au redéploiement. |

`Report.PdfPath` ne garde que le nom du fichier, de la forme `report-{id}-{aléatoire}.pdf`, jamais un chemin.

## Tests

- `sleeptracker.Tests/Reports/ReportServiceTests.cs` couvre :
  - exactement 1 crédit par rapport, double demande et double génération comprises ;
  - la réservation du crédit ;
  - avec un solde de 0, aucun rapport et aucun débit ;
  - un échec de l'IA ou une réponse invalide : rapport retiré, aucun débit, erreur journalisée ;
  - les plages invalides ;
  - le PDF d'un autre utilisateur, introuvable ;
  - le nettoyage au démarrage.
- `ReportScoresBuilderTests.cs` : les moyennes, la régularité et le déterminisme.
- `DemoAiReportWriterTests.cs` : le texte de démonstration traduit et l'ordre des recommandations.
- Envoi par courriel, dans `ReportServiceTests.cs` :
  - un rapport terminé part à l'adresse du compte avec son PDF ;
  - le rapport d'un autre utilisateur, ou en cours, est refusé ;
  - sans SMTP, l'envoi n'est pas proposé ;
  - un vrai courriel arrive dans Mailpit avec le bon PDF (test ignoré si Mailpit ne tourne pas).
- `EmailMaskTests.cs` : l'adresse masquée.
- `Controllers/ReportsControllerTests.cs` : le 422 avec message, le 404 (rapport et envoi) et l'utilisateur pris dans la session.
