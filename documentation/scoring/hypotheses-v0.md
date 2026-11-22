# Score de Sommeil — hypothèses du barème v0

Le cahier des charges (section 6) fixe les composantes et leurs maximums : Durée 40, Qualité 30 (subjective 15 + efficacité 10 + repos 5), Régularité 30 (écart-type coucher 15 + lever 15, sur 14 jours). Il renvoie à un « barème client » que le client n'a pas fourni.

**Les seuils, pentes et pénalités ci-dessous sont des décisions d'équipe**, en attendant la validation du client. Ils se changent dans la section `Scoring` de `backend-dotnet/sleeptracker/sleeptracker/appsettings.json`, sans toucher au code (classe `ScoringOptions`, validée au démarrage de l'app : seuil bas ≥ seuil haut, pourcentage hors de 0 à 100, minutes négatives ou clé inconnue bloquent le démarrage).

**Les maximums de points ne sont pas configurables** : Durée 40, Qualité 30 (15 + 10 + 5), Régularité 30 (15 + 15), total 100, habitudes 100. Ils viennent du cahier des charges et des contraintes CHECK de `SleepScore` (`CK_SleepScore_*`), et sont des constantes de `SleepScoreCalculator`. Un test vérifie qu'aucun barème valide ne peut produire un score que la base refuserait. Après un changement de barème, changer aussi `Scoring:Version`, puis recalculer les scores existants avec `ISleepScoreService.RecalculateAllAsync`.

Le score est un indicateur de suivi, **jamais un diagnostic médical**.

Code : `sleeptracker.Domain/Services/Scoring/SleepScoreCalculator.cs` (calcul pur, déterministe) et `sleeptracker.Infrastructure/Services/Scoring/SleepScoreService.cs` (enregistrement). Tests : `sleeptracker.Tests/Scoring/`.

## Règles communes

| Règle | Valeur v0 | Clé de configuration | Justification |
|---|---|---|---|
| Date d'une nuit | date du réveil | — | C'est le jour où l'utilisateur saisit sa nuit et la consulte. |
| Temps au lit | lever − coucher, + 24 h si lever ≤ coucher | — | Une nuit normale traverse minuit ; lever = coucher compte 24 h au lit. |
| Durée réelle | temps au lit − endormissement − réveils × 5 min, planchée à 0 | `MinutesPerAwakening` | Formule du cahier des charges ; 5 min par réveil y est indiqué. |
| Arrondi | chaque composante arrondie une seule fois (somme de ses parties), à l'entier, `.5` vers le haut, puis bornée à son maximum | — | Évite les écarts dus à des arrondis successifs ; même règle partout. |
| Score total | Durée + Qualité + Régularité (0-100) | — | Formule du cahier des charges. |
| Version | `v0` | `Version` | Recopiée dans le détail de chaque score, pour savoir avec quel barème il a été calculé. |

## Durée (0-40)

| Règle | Valeur v0 | Clé de configuration | Justification |
|---|---|---|---|
| Écart à l'objectif | \|durée réelle − objectif de l'utilisateur\| | — | L'objectif (`AppUser.TargetSleepHours`) est propre à chacun ; dormir trop compte aussi. |
| Tous les points | écart ≤ 30 min | `Duration:FullPointsMaxDeviationMinutes` | Une demi-heure de différence d'une nuit à l'autre est normale. |
| Aucun point | écart ≥ 180 min | `Duration:ZeroPointsMinDeviationMinutes` | Trois heures d'écart, c'est une nuit nettement trop courte ou trop longue. |
| Entre les deux | linéaire | — | Simple à expliquer, sans palier brutal. |

## Qualité (0-30)

| Règle | Valeur v0 | Clé de configuration | Justification |
|---|---|---|---|
| Subjective | QualityRating × 1,5, au plus 15 | `Quality:SubjectivePointsPerRating` (maximum 15 : constante) | La note 10 donne exactement le maximum du cahier des charges. |
| Efficacité | durée réelle ÷ temps au lit | — | Définition usuelle de l'efficacité du sommeil. |
| Efficacité, tous les points | ≥ 85 % | `Quality:EfficiencyFullPointsPercent` | Seuil couramment cité pour une bonne efficacité de sommeil. |
| Efficacité, aucun point | ≤ 65 % | `Quality:EfficiencyZeroPointsPercent` | En dessous, plus d'un tiers du temps au lit se passe éveillé. |
| Efficacité, entre les deux | linéaire, au plus 10 | — (maximum : constante) | Même principe que la durée. |
| Repos | RefreshmentRating × 0,5, au plus 5 | `Quality:RefreshmentPointsPerRating` (maximum 5 : constante) | La note 10 donne exactement le maximum du cahier des charges. |

## Régularité (0-30)

| Règle | Valeur v0 | Clé de configuration | Justification |
|---|---|---|---|
| Fenêtre | 14 jours se terminant à la date de la nuit (incluse) | `Routine:WindowDays` | Durée indiquée par le cahier des charges ; la nuit notée en fait partie. |
| Données insuffisantes | moins de 3 nuits → 15, détail « données insuffisantes » | `Routine:MinimumNights`, `Routine:InsufficientDataPoints` | Un écart-type sur 1 ou 2 nuits ne veut rien dire ; 15 = moitié des points, ni bonus ni pénalité. |
| Passage de minuit | heures converties en minutes depuis 18 h | `Routine:DayStartHour` | 23 h 30 et 0 h 30 restent à 1 h d'écart au lieu de 23 h. |
| Mesure | écart-type de population des couchers, puis des levers | — | On décrit les nuits saisies, pas un échantillon. |
| Tous les points | σ ≤ 30 min (15 pour le coucher, 15 pour le lever) | `Routine:FullPointsMaxStdDevMinutes` (maximums 15 + 15 : constantes) | Une demi-heure de variation reste une routine régulière. |
| Aucun point | σ ≥ 90 min | `Routine:ZeroPointsMinStdDevMinutes` | Une heure et demie de variation n'est plus une routine. |
| Entre les deux | linéaire | — | Même principe que la durée. |

## Score d'habitudes (0-100, informatif)

100 moins les pénalités, planché à 0. Il n'entre pas dans le Score de Sommeil.

| Règle | Valeur v0 | Clé de configuration | Justification |
|---|---|---|---|
| Pas de HabitEntry pour la date | score 0, détail `habitScoreAvailable: false` | — | Ne pas inventer de bonnes habitudes ; l'interface peut afficher « non renseigné ». |
| Caféine | après 14 h → −15 ; aucune caféine (vide) → 0 | `Habits:CaffeineCutoff`, `Habits:CaffeinePenalty` | La caféine reste active plusieurs heures. Une caféine entre minuit et 14 h n'est pas pénalisée. |
| Alcool | −5 par verre, au plus −25 | `Habits:AlcoholPenaltyPerDrink`, `Habits:AlcoholMaxPenalty` | L'alcool fragmente le sommeil ; le plafond évite qu'un seul critère écrase le score. |
| Écran avant le coucher | 30 à 60 min → −8 ; plus de 60 min → −15 | `Habits:ScreenModerateMinMinutes`, `Habits:ScreenModerateMaxMinutes`, `Habits:ScreenModeratePenalty`, `Habits:ScreenHighPenalty` | Moins de 30 min est jugé négligeable ; au-delà d'une heure, l'effet est plus marqué. |
| Stress | −(niveau − 1) × 2 | `Habits:StressBaselineLevel`, `Habits:StressPenaltyPerLevel` | Le niveau 1 (bas de l'échelle) ne pénalise pas ; le niveau 10 coûte 18 points. |
| Sieste | plus de 30 min → −10 | `Habits:NapMaxMinutes`, `Habits:NapPenalty` | Une sieste courte est sans effet ; une longue retarde l'endormissement. |
| Exercice | 0 min → −10 | `Habits:NoExercisePenalty` | L'activité physique favorise le sommeil ; seule l'absence totale est pénalisée. |
| Plancher | 0 | — (point de départ 100 : constante) | Un score négatif n'aurait pas de sens. Avec le barème v0, le pire cas vaut 7. |

## Recalcul

- Enregistrer, modifier ou supprimer une nuit change aussi la régularité des 13 nuits suivantes (`Routine:WindowDays` − 1) : `ComputeAndSaveAsync` les recalcule.
- Une nuit supprimée perd son score.
- Le détail du calcul (valeurs intermédiaires et version) est enregistré dans `SleepScore.ComponentsJson`.
