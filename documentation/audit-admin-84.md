# Audit des parcours administratifs — #84

Base : branche locale issue des trois commits de #83, non encore intégrés à main au démarrage de cette passe. Ne pas perdre cette dépendance lors de la MR.

## Constats et corrections

1. Les raccourcis « articles en attente » et « candidatures en attente » ouvraient les listes générales. Correction : transmettre respectivement `state=Submitted` et `status=Pending` ; test HTTP des liens et des destinations.
2. Les écrans articles et candidatures interdisaient déjà le cache, mais cette règle manquait à l’accueil, aux utilisateurs, au matériel et au journal d’audit. Correction : harmonisation des en-têtes HTTP pour les réponses administratives ; cela ne remplace pas les autorisations.
3. Les catalogues d’articles et de matériel chargeaient l’ensemble des résultats. Correction : pagination de 20 éléments côté base, avec filtres conservés, pages bornées et ordre stable.

4. Le bouton Publier d’un article planifié retournait un succès sans avancer sa date : correction pour publier immédiatement, avec une seule trace d’audit en cas de nouvel appel. Le contrôle des articles nécessitant une révision reste inchangé.

## Couvertures déjà présentes

- Policies distinctes pour les cinq rôles ; recalcul des scores réservé à SuperAdmin.
- Validation du security stamp à chaque requête et rejet des comptes inactifs.
- Contrôles de rôle côté service pour les changements de comptes, protections contre l’auto-suspension et confirmations des rôles privilégiés.
- Confirmation de suppression des articles et du matériel ; confirmation d’acceptation d’une candidature, motif obligatoire au refus, suppression du CV après décision.
- Filtres comptes, audit, articles, matériel et candidatures ; statistiques et comparaison restreintes par rôle depuis #83.

## Limites et suites possibles

- Pas de date de soumission dans le modèle Article : ne pas afficher une ancienneté fictive. Un ajout de champ et une stratégie pour les articles existants nécessitent un morceau distinct.
- Clics affiliés seulement cumulatifs : un historique par période nécessite une nouvelle collecte.
- Les retours après édition reviennent encore à la liste générale ; conservation du contexte à traiter séparément.
- Les services des catalogues reposent sur les contrôleurs protégés pour leur accès. Ne pas les exposer directement à une future API IA.
- Cette passe ne constitue pas un audit de sécurité exhaustif ni une validation de toutes les intégrations externes.

## Vérification de cette passe

- Tests HTTP des raccourcis filtrés et des en-têtes no-store/no-cache des six sections.
- Tests de pagination sur des catalogues de 46 éléments : filtrage avant pagination, 20 éléments par page, ordre stable à titre/nom identique, bornes des pages, absence de doublons, liens fonctionnels et résultats vides.
- Captures du HTML produit par les tests avec les styles et scripts réels : catalogues articles/matériel à 375 px sombre et 1280 px clair, sans débordement horizontal de la page. Pas de modification de la base de développement pour cette vérification.
- Tests existants de rôles, antiforgery, validation FR/EN/ES, candidatures, comptes et workflows éditoriaux inclus dans la suite complète.
- Les interactions clavier et tous les parcours dans un navigateur connecté n’ont pas fait l’objet d’un contrôle manuel exhaustif. Les tests d’intégration Ollama restent optionnels et non exécutés ici.

Validation finale de cette passe : build Release et suite .NET complète réussis, 1 065 tests réussis, 3 tests Ollama ignorés. Aucun push des commits réalisé.
