# Synthèse IA des statistiques admin — #87

Une seule vue d’ensemble s’adapte aux rôles cumulés. Le bouton « Résumer cette période » se trouve sous la comparaison des périodes. Les administrateurs disposant de statistiques temporelles peuvent le demander ; AdminMateriel seul n’a pas de synthèse temporelle, faute d’historique daté des clics affiliés.

## Données et droits

Le serveur recalcule les statistiques à partir du compte connecté et relit ses rôles dans SQL. L’appel à Ollama contient uniquement les bornes des deux périodes et les lignes de comparaison autorisées : libellé technique constant, totaux, état complet/partiel, différence et pourcentage déjà calculés. Ni identifiant de compte, ni courriel, ni titre d’article, ni notes, ni contenu utilisateur. Aucun outil/MCP ni accès SQL pour le modèle.

Les droits sont relus après l’appel : si le périmètre a changé ou si le compte est suspendu, le résultat n’est pas exposé. Les agrégats ne constituent pas un instantané transactionnel global ; une activité concurrente peut faire différer légèrement la synthèse des chiffres chargés précédemment sur la page.

## Configuration

Le service réutilise `Reports:Ai` (configuration validée existante) : `Provider=Ollama`, `BaseUrl=http://127.0.0.1:11434/`, `Model=qwen3:8b`, `TimeoutSeconds=120` par défaut. Auto et Disabled ne produisent aucune fausse synthèse de démonstration.

Depuis la solution backend :

```bash
Reports__Ai__Provider=Ollama dotnet run --project sleeptracker
```

Ollama doit être lancé et le modèle installé. L’interface fonctionne en FR/EN/ES. Aucun nouveau secret, aucune migration et aucun changement du frontend React.

## Protections et limites

- POST `/Admin/Summary`, antiforgery, politique admin, absence de cache et deux requêtes par minute par compte.
- Les seules entrées client sont les dates et le regroupement ; aucun total ni prompt transmis par le navigateur n’est utilisé.
- Réponse Ollama non diffusée en streaming, JSON strict, 1 200 caractères maximum ; limite de transport existante à 64 Kio, délai et annulation propagée, redirections HTTP désactivées.
- Les chiffres et dates cités doivent être présents dans les agrégats. Le HTML est rejeté et l’interface affiche le texte avec `textContent`.
- Ce contrôle ne prouve pas le sens des phrases : un chiffre autorisé peut être mal interprété. Le texte reste explicitement une interprétation à vérifier, sans causalité garantie. Les périodes partielles ont aussi un avertissement indépendant du modèle.
- Un changement de statistiques abandonne la réponse en cours. Les erreurs 422/403/429/503/504 ont un message localisé et une nouvelle tentative ; aucune exception brute n’est exposée.
- La synthèse requiert JavaScript, mais les statistiques et les tableaux restent consultables sans lui.

## Validation

Tests automatisés : matrice des rôles, absence de données personnelles dans le contrat, retrait de rôle pendant l’appel, fournisseur désactivé, JSON et chiffres invalides, dates étrangères, timeout, annulation, antiforgery, absence de cache, limite distincte par compte.

Essai local explicite avec de vrais appels à Qwen et des agrégats fictifs :

```bash
SLEEPTRACK_TEST_ADMIN_OLLAMA=1 dotnet test --filter FullyQualifiedName~Ollama_local_produit_une_synthese
```

Vérification Chrome sur les pages Razor de test, en FR/EN/ES, à 375 px sombre et 1280 px clair : chargement, erreurs, nouvelle tentative, texte échappé, abandon d’une réponse tardive, absence de débordement et d’erreur JavaScript. Les réponses du navigateur étaient simulées pour exercer ces états ; les appels réels sont couverts séparément par le test Ollama. Aucun ignore impeccable ajouté.
