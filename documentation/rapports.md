# Rapports premium

Un rapport analyse les nuits d'une période choisie et coûte 1 crédit (cahier des charges 4.F et 4.I, issue #20). Il contient :
- le Score de Sommeil moyen, la durée et la qualité moyennes ;
- la décomposition du score (durée, qualité, régularité) ;
- le score nuit par nuit ;
- le Score d’habitudes moyen et le lien observé entre les habitudes saisies et la nuit suivante ;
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
   2. `IAiReportWriter` produit un résumé à partir des chiffres de sommeil et des recommandations encadrées. Le résultat est enregistré dans `Report.RecommendationsJson`.
   3. QuestPDF produit le PDF dans la langue de la demande, enregistré hors de `wwwroot`. Ce fichier marque le rapport terminé et sert de repli (voir [PDF](#pdf)).
   4. Dans une même transaction, le rapport est terminé et 1 crédit est débité : transaction `Spend`, montant −1, référence `report:{id}`.
3. **Fin** : le rapport demandé est suivi sur la page jusqu’à ce qu’il soit prêt ou en échec. Une vérification périodique actualise la demande en cours. SignalR actualise aussi l’historique quand une demande lancée ailleurs se termine. Un lien « Actualiser » reste disponible pendant la génération.

**Le crédit n'est débité que si tout a réussi.** Si l'IA échoue, si sa réponse est invalide, si le PDF échoue ou si le solde ne suffit plus :
- le rapport en cours est retiré et son fichier supprimé ;
- l'erreur est journalisée avec l'identifiant du rapport ;
- l'utilisateur est prévenu.

Au démarrage, `PendingReportCleanup` retire les rapports restés en cours, puisque la file de tâches est en mémoire.

Le modèle `Report` du cahier des charges n'a pas changé : un `PdfPath` vide sert d'état « en cours ».

## IA locale via Ollama (issue #46)

Le backend appelle directement `POST /api/chat` avec `LocalAiReportWriter` : pas de MCP, de n8n,
ni de nouvel endpoint public. Le modèle de départ est `qwen3:8b`, hébergé sur le Mac de développement.
La génération utilise `stream: false`, `think: false`, une température de 0 et un schéma JSON explicite.
Le modèle est interchangeable par configuration, sous réserve de supporter ce contrat.

| `Reports:Ai:Provider` | Effet |
|---|---|
| `Auto` (défaut) | Démonstration en Development/Testing ; génération indisponible ailleurs. |
| `Ollama` | Vraie rédaction via l'API configurée, y compris en développement. |
| `Disabled` | Génération indisponible dans tous les environnements. |

Une panne d'Ollama ne provoque jamais un remplacement silencieux par le texte de démonstration.
`IsAvailable` indique qu'un fournisseur est configuré, pas que le serveur répond actuellement.
La panne est détectée lors de la génération ; le rapport échoue sans débit et la réservation est libérée.

### Installation et activation locale

1. Installer l'application depuis [Ollama pour macOS](https://ollama.com/download/mac) et la lancer.
2. Télécharger le modèle : `ollama pull qwen3:8b` (environ 5,2 Go ; la mémoire d'exécution est supérieure).
3. Depuis `backend-dotnet/sleeptracker/sleeptracker/`, activer le fournisseur sur son poste :

```bash
dotnet user-secrets set "Reports:Ai:Provider" "Ollama"
dotnet run
```

Aucun compte cloud ni clé API n'est nécessaire. Le modèle téléchargé est stocké par défaut dans
`~/.ollama/models`. Garder l'application à son emplacement d'installation pour ne pas casser
le lien de la commande `ollama` ni les chemins du processus déjà lancé.

| Configuration | Défaut | Rôle |
|---|---|---|
| `Reports:Ai:Provider` | `Auto` | `Auto`, `Ollama` ou `Disabled` |
| `Reports:Ai:BaseUrl` | `http://127.0.0.1:11434/` | Origine HTTP(S), sans chemin, identifiants, paramètres ni fragment |
| `Reports:Ai:Model` | `qwen3:8b` | Nom du modèle local téléchargé ; modèles cloud refusés |
| `Reports:Ai:TimeoutSeconds` | `120` | Délai de toute la requête, corps compris ; de 1 à 600 secondes |

Les variables d'environnement utilisent `__`, par exemple `Reports__Ai__Provider=Ollama`.
Pour revenir au comportement initial : `dotnet user-secrets remove "Reports:Ai:Provider"`.
Une configuration invalide empêche le démarrage avec une erreur de validation.

Si le backend tourne dans Docker Desktop sur le Mac, utiliser `http://host.docker.internal:11434/`
comme origine et vérifier que le serveur accepte cette connexion. `127.0.0.1` dans un conteneur
ne désigne pas le Mac. Si une écoute réseau est nécessaire, la restreindre au réseau prévu :
l'API Ollama locale ne doit pas être exposée publiquement sans contrôle d'accès. En dehors du Mac,
il faut prévoir un serveur de modèle joignable ; un Mac arrêté ou en veille ne peut pas servir les rapports.
Ce ticket ne met pas en place un hébergement permanent en production.

### Données et validation

- **Données envoyées** : projection explicite des dates de début/fin, nombre de nuits et de nuits notées,
  moyennes des scores et de leurs composantes, durée moyenne, objectif, écart moyen, qualité moyenne,
  écarts-types des horaires. `NightList` n'est pas transmis. Jamais de nom, courriel, notes ou identifiant utilisateur.
- **Données conservées** : `ScoresJson` contient toujours les chiffres internes et les nuits détaillées nécessaires
  au PDF ; `RecommendationsJson` conserve la réponse validée et sa source `ollama:<modèle>`.
- **Réponse** : JSON `summary`, `items[]` avec `title` et `text` ; 1 à 5 conseils, résumé de 1500 caractères maximum,
  titres de 120 et textes de 600. Propriétés supplémentaires refusées dans le contenu narratif.
  Réponse HTTP limitée à 64 Kio, y compris sans Content-Length ; réponse interrompue/tronquée refusée.
- **Erreurs** : délai, annulation, HTTP en échec, JSON ou texte invalide font échouer le rapport sans débit.
  Les corps de réponses et les exceptions externes ne sont pas repris dans les messages d'erreur journalisés.
- **Score et contenu** : le modèle rédige le résumé et sélectionne des identifiants de conseils généraux.
  C# contrôle ces identifiants et fournit les textes traduits. Les pistes sur les habitudes sont calculées dans
  SleepTrack. Le résumé reste en texte libre, avec les limites de fidélité que cela implique.
- **Langue** (#104) : le texte est rédigé dans la langue de la demande (un échec fait échouer le rapport, sans débit),
  puis dans les deux autres langues, sans crédit supplémentaire ; un échec dans ces langues est seulement journalisé.
  Les conseils IA reprennent dans chaque langue les identifiants choisis dans la langue de la demande.
  `RecommendationsJson` garde `source`, `summary`, `items` et ajoute `language` et `translations` (langue → `summary`, `items`).
  À la lecture, le texte de la langue courante est servi s'il existe. Sinon (rapports plus anciens, langue manquante) :
  texte de démonstration recalculé depuis les chiffres ; texte d'origine s'il est déjà dans cette langue ; sinon conseils
  IA retraduits d'après leurs identifiants et résumé factuel reconstitué depuis les chiffres, signalé comme tel
  (`summaryFromScores`). Aucun appel à l'IA ni débit lors d'un changement de langue. Le PDF suit la même règle
  (voir [PDF](#pdf)).
- **Exécution** : la file existante traite les tâches une à une. Une génération lente retarde les autres tâches ;
  le délai est borné et aucune relance automatique n'est ajoutée.

### Vérification

Les tests HTTP simulés ne nécessitent pas Ollama. Ils couvrent le contrat, les données autorisées,
les langues transmises, les erreurs, les limites et la sélection du fournisseur.
Un test d'intégration facultatif utilise des données synthétiques en SQLite, le vrai modèle,
QuestPDF et le service de téléchargement, puis vérifie le débit unique :

```bash
# Depuis backend-dotnet/sleeptracker/
SLEEPTRACK_TEST_OLLAMA=1 dotnet test --configuration Release --filter 'FullyQualifiedName~Ollama_local_produit'
```

Ajouter `SLEEPTRACK_TEST_OLLAMA_OUTPUT=/tmp/sleeptrack-46-pdf` pour exporter les PDF et les réponses
synthétiques avec leur durée, à des fins de revue. Sans activation, ces trois cas sont ignorés en CI.
Ce test couvre les services jusqu'au PDF, pas les interactions dans le navigateur.

Essai du 29 novembre 2026 : Ollama 0.40.19, `qwen3:8b`, Mac M4 Pro 24 Go, trois nuits synthétiques.
Après clarification des consignes (qualité ressentie distincte des composantes et conseils limités à des pistes
prudentes), les trois parcours sont réussis : FR 9,9 s, EN 8,9 s, ES 11,6 s, génération et stockage PDF inclus.
PDF inspectés visuellement, sans texte coupé ; FR/EN sur une page et ES sur deux (mention finale sur la seconde).
Les chiffres cités ont été vérifiés sur ces échantillons. Le style reste perfectible et les consignes ne garantissent
pas à elles seules la fidélité de toutes les générations. Ces durées ne sont pas un benchmark de charge.

Références : [API chat](https://docs.ollama.com/api/chat),
[sorties structurées](https://docs.ollama.com/capabilities/structured-outputs).

## Liens habitudes → score (évolution #55)

La page Habitudes (`/Tracking/Habits`, et `/app/habits` en React) montre une carte « Vos habitudes et votre score ».
C'est une évolution hors cahier des charges ; elle **ne coûte aucun crédit** (seuls les rapports premium en consomment).

- **Calcul en C#** (`Services/Habits/HabitScoreLinks.cs`, pur et déterministe) : sur les 90 dernières nuits, chaque journée
  d'habitudes D est associée au `SleepScore` de la nuit qui suit, datée D + 1 (`Services/Habits/HabitNight.cs`) : les
  habitudes du jour (caféine, écrans du soir…) précèdent cette nuit-là. Les expériences personnelles (#56) suivent la même
  règle. Le score d'habitudes, qui ne dépend que des habitudes, reste rangé avec le `SleepScore` de même date.
  Pour six habitudes (caféine après `Scoring:Habits:CaffeineCutoff`, alcool, écrans ≥ `ScreenModerateMinMinutes`,
  exercice ≥ 30 min, stress ≥ 6/10, sieste > `NapMaxMinutes`), on compare le score moyen avec et sans l'habitude.
  Il faut au moins 5 nuits de chaque côté ; sinon aucune moyenne n'est donnée et la carte explique pourquoi.
  Un écart de moins de 3 points est affiché « pas de différence nette ». Aucun vert ni rouge.
- **Dans les rapports** : la section « Vos habitudes et la nuit qui suit » présente le Score d’habitudes
  moyen sur les jours saisis et scorés de la période, puis les mêmes comparaisons que la page Habitudes sur les
  nuits du rapport. Les dates des scores d’habitudes restent celles des journées saisies. Les comparaisons
  associent ces journées aux nuits qui les suivent. Si le Score de sommeil moyen est plus bas avec la
  caféine tardive, l’alcool ou des écrans au-dessus du seuil, SleepTrack propose d’essayer quelques jours
  en ajustant l’habitude qui présente le plus grand écart défavorable. La piste reprend le seuil mesuré.
  Le tableau « Nuit par nuit » des nouveaux rapports indique le Score d’habitudes de la veille à côté du
  Score de sommeil. Un tiret indique que le score de la veille est indisponible. Le rapport conserve
  les scores calculés au moment de la génération. Le PDF d’un rapport plus ancien, rendu à nouveau depuis ces
  chiffres, affiche un tiret dans cette colonne.
- **Formulation** : `IHabitLinksWriter`, choisi par `Reports:Ai:Provider` comme les rapports (Ollama, démonstration en
  Development/Testing, indisponible ailleurs). L'appel commun à Ollama est dans `Services/Reports/Ai/OllamaJsonChat.cs`.
  Seuls des chiffres agrégés sont envoyés (description générique de l'habitude, nombres de nuits, moyennes, écarts) :
  jamais de nom, courriel, notes, identifiant ni date. Réponse JSON `{ "summary": "…" }` de 600 caractères au plus ;
  chaque nombre cité doit venir des chiffres transmis, sinon le texte sans IA est gardé (le sens n'est pas vérifié).
- **Repli sans IA** : la page affiche d'abord un texte rédigé en C# (`HabitLinksText`) ; `habits.js` (ou le client React)
  demande ensuite la formulation (`GET /Tracking/Habits/Links/Narrative`, `GET /api/habit-links/narrative`) et ne remplace
  le texte que si elle arrive. Sans fournisseur, en cas d'erreur ou de délai dépassé, le texte sans IA reste.
- **Cache** : une formulation est gardée 12 h en mémoire par utilisateur, langue et chiffres ; après un échec, le texte
  sans IA est gardé 5 min. Une seule formulation IA à la fois : si le modèle est déjà occupé par une autre carte,
  le texte sans IA est renvoyé tout de suite (sans attente ni cache). Les rapports ne passent pas par ce verrou.
- **Texte** : la carte rappelle toujours qu'il s'agit d'une association observée dans les saisies de l'utilisateur,
  pas d'une cause ni d'un diagnostic médical.
- **API** : `GET /api/habit-links?lang=fr|en|es` (chiffres, texte sans IA, `canFormulate`) et
  `GET /api/habit-links/narrative?lang=…` (204 sans habitude comparable). `lang` suit la langue du client React.

## PDF

- `QuestPdfReportRenderer` (`Services/Reports/Pdf`) est le seul endroit qui dépend de QuestPDF, et un test d'architecture le vérifie.
- **Langue** (#104) : l'aperçu, le téléchargement et la pièce jointe du courriel sont rendus à la demande dans la langue
  courante (`ReportPdfSource`), à partir de `ScoresJson` et du texte résolu pour cette langue, avec la date de la
  demande dans le fuseau du profil. `ReportPdfBuilder` construit le contenu, à la génération comme à la lecture.
  Aucun crédit, aucun recalcul des chiffres. Le fichier enregistré à la génération (langue de la demande) n'est servi
  qu'en repli, si les chiffres ou le texte enregistrés sont illisibles ou si le rendu échoue (avertissement journalisé
  avec l'identifiant du rapport) ; sans ce fichier, 404. Deux rendus du même rapport ont le même contenu, mais pas
  forcément les mêmes octets (QuestPDF y inscrit l'heure de création).
- **Licence** : licence Community de QuestPDF, gratuite pour les projets éducatifs et les organisations sous un seuil de revenus (voir le site de QuestPDF). Elle est déclarée dans le code.
- **Polices** : Inter et Fraunces sont intégrées à l'app (`Assets/Fonts`, licence OFL, fichiers de licence à côté). Le PDF a donc la typographie de l'app, même dans l'image Docker sans polices système.
- **Couleurs** : celles du thème clair de `wwwroot/css/variables.css`, puisqu'un PDF n'a pas de thème sombre.
- **Ouverture** : « Ouvrir le PDF dans un nouvel onglet » utilise `GET /Reports/Pdf/{id}/{fileName}`. Le lecteur
  du navigateur affiche le PDF et propose le téléchargement. L’adresse directe `GET /Reports/Download/{id}`
  sert aussi le fichier en pièce jointe. Le service vérifie le propriétaire. Un rapport d’un autre utilisateur,
  en cours ou inexistant donne 404.

## Envoi par courriel (issue #35)

- Le bouton « Envoyer par courriel » apparaît seulement sur un rapport terminé, et seulement si un serveur SMTP est configuré (voir [setup-courriel.md](setup-courriel.md)). La page affiche l'adresse masquée : `a•••@exemple.com`.
- `POST /Reports/Email/{id}` met l'envoi en file (`report-email`). Le rapport d'un autre utilisateur, ou en cours, donne 404.
- `ReportMailer` envoie le courriel :
  - toujours à l'adresse du compte, jamais à une adresse saisie ;
  - avec le PDF en pièce jointe ;
  - dans la langue de la demande, PDF compris.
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
- `ReportLanguageTests.cs` (#104) : texte, PDF et pièce jointe dans la langue courante sans nouveau débit, rapports
  plus anciens, et repli sur le fichier enregistré si le rendu échoue ou si les chiffres sont illisibles.
- `EmailMaskTests.cs` : l'adresse masquée.
- `Controllers/ReportsControllerTests.cs` : le 422 avec message, le 404 (rapport et envoi) et l'utilisateur pris dans la session.
