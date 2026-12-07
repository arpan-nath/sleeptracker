# Paiements Stripe en mode test

Le backend de l’issue #36 crée une session Stripe Checkout à partir d’un `CreditPackage` actif. Le forfait initial contient 30 crédits pour 10 USD. Le serveur enregistre le prix et les crédits dans `Order`, puis retourne l’URL de Checkout. Seul un webhook signé confirmant un paiement peut ajouter les crédits.

## Configuration locale

Depuis `backend-dotnet/sleeptracker/`, configurer les valeurs suivantes dans les user-secrets du projet `sleeptracker` :

| Clé | Valeur à fournir |
| --- | --- |
| `Stripe:SecretKey` | Clé secrète de test du compte Stripe, préfixe `sk_test_` ou `rk_test_`. |
| `Stripe:WebhookSecret` | Secret de signature `whsec_…` fourni par le listener local ou par la destination webhook. |
| `Stripe:PublicBaseUrl` | Hors développement seulement : adresse publique HTTPS de l’app (ex. `https://sleeptrack.example`), base des retours de Checkout. Facultative en local. |

Utiliser `dotnet user-secrets set <clé> <valeur> --project sleeptracker`. Ne pas mettre les secrets dans `appsettings.json`, les logs ou le dépôt. En environnement hébergé, utiliser les variables `Stripe__SecretKey`, `Stripe__WebhookSecret` et `Stripe__PublicBaseUrl`.

Chaque achat revient dans l’interface qui l’a lancé (issue #86). Depuis React (`POST /api/credits/checkout`), les URL de retour sont `/app/credits?payment=returned` et `/app/credits?payment=canceled` sur l’origine du client, acceptée seulement si elle figure dans `IdentityServer:ReactOrigins` (en production, l’adresse publique de l’app : voir [deploiement.md](deploiement.md)) ; sinon l’achat React répond 503. Depuis Razor, les URL de retour (`/Credits?payment=returned` et `/Credits?payment=canceled`) partent de `Stripe:PublicBaseUrl`. En développement, sans cette valeur, elles reprennent l’adresse de la requête qui lance l’achat : le retour fonctionne donc avec le profil `http` (port 5175) comme avec `https` (port 7073). Hors développement, l’en-tête `Host` n’est jamais utilisé (derrière un proxy, il peut viser une adresse interne) : sans `Stripe:PublicBaseUrl`, l’achat est indisponible. Les anciennes clés `Stripe:SuccessUrl` et `Stripe:CancelUrl` ne sont plus lues et peuvent être retirées des user-secrets. HTTPS est exigé, sauf HTTP sur l’adresse de boucle locale. Les clés réelles et les événements `livemode=true` sont refusés par cette intégration de test. Le reste de l’application fonctionne sans configuration Stripe ; les endpoints de paiement renvoient alors 503 lorsqu’ils ont besoin d’une valeur manquante.

Le SDK installé est `Stripe.net` 53.2.0, associé à l’API `2026-11-18.endive`. Configurer la destination webhook avec cette version. Une incompatibilité de version peut produire un refus 400, même si la signature est valide. Vérifier cette version lors d’une mise à jour du SDK.

La migration `RetireContrainteTypeCredit` retire seulement `CK_CreditTransaction_Type`. Elle est appliquée au prochain démarrage en développement par le mécanisme de migration existant. Pour l’appliquer explicitement :

```bash
dotnet ef database update --project sleeptracker
```

Le retour arrière rétablit la liste de types 0, 1 et 2 : il échouera si de nouveaux types ont été enregistrés entre-temps.

## Devise locale (issue #79)

Le prix des forfaits reste enregistré en USD (`PriceUsd`, `AmountUsd`). La session Checkout active l’Adaptive Pricing de Stripe (`adaptive_pricing.enabled=true`) : Stripe détermine la localisation du client et affiche puis facture le montant converti dans sa devise (CAD au Canada, EUR dans la zone euro…). Les frais de conversion (2 à 4 %) sont inclus dans le prix converti et payés par le client ; l’application ne paie aucun frais supplémentaire. Une session non admissible reste affichée en USD.

Avec l’API `2026-11-18.endive`, la session et le webhook gardent la devise et le montant d’origine (`currency=usd`, `amount_total=1000`) ; la devise payée apparaît dans `presentment_details`. Les contrôles du webhook restent donc en USD.

Prérequis : Stripe n’applique l’Adaptive Pricing que si la devise du prix (USD) fait partie des devises de règlement du compte. Un compte qui ne règle qu’en CAD garde l’affichage en USD même avec l’option activée ; vérifier ce point dans le Dashboard Stripe avant d’interpréter le test.

Vérification : depuis le Canada, la page Checkout doit afficher le prix en CAD. Stripe documente aussi la simulation d’un pays en mode test avec un courriel `test+location_FR@example.com` transmis comme `customer_email` à la création de la session ; l’application ne transmet pas ce champ, cette simulation demande donc un changement local temporaire.

## Endpoints

| Endpoint | Protection et comportement |
| --- | --- |
| `POST /Credits/Checkout` | Utilisateur connecté et jeton antiforgery. Reçoit `packageId` dans le formulaire ; redirige vers Checkout après sauvegarde de la commande. Retour sur `/Credits` avec un message si l’offre n’est plus disponible ou si Checkout ne peut pas être ouvert. |
| `POST /payments/stripe/webhook` | Corps JSON brut et en-tête `Stripe-Signature`. Aucun cookie ni jeton antiforgery ; la signature authentifie Stripe. Taille maximale du corps : 1 Mio. |

Le contrôleur Checkout est un adaptateur MVC utilisé par le formulaire Razor de `/Credits`. Les contrôleurs API pourront appeler `IPaymentService.CreateCheckoutAsync` et retourner le `CheckoutDto` en JSON après leur propre authentification et leur protection contre les requêtes forgées.

Se connecter puis ouvrir `/Credits` (également accessible depuis le menu du compte). La page affiche les données de `ICreditService`. Le bouton est désactivé si la configuration Stripe est incomplète ; un historique vide et l’absence de forfait actif ont chacun leur message. Les textes sont localisés en français, anglais et espagnol. Un POST anonyme ou sans jeton antiforgery doit être refusé. Le prix, les crédits et l’identifiant utilisateur sont déterminés côté serveur.

Une visite de l’URL de succès n’ajoute aucun crédit et ne prouve pas que le webhook a fini. La page doit relire le solde. Un retour par l’URL d’abandon ne marque pas immédiatement la commande comme annulée : le paiement peut encore être repris jusqu’à l’expiration de la session.

## Traitement du webhook

- `checkout.session.completed` et `checkout.session.async_payment_succeeded` : traiter uniquement `payment_status=paid`, `mode=payment`, la devise USD et le montant exact enregistré sur la commande.
- `checkout.session.expired` : passer une commande encore en attente à `Canceled`, sans crédit.
- Autres événements et sessions non payées : acquitter sans ajouter de crédit.
- Signature ou paiement incohérent : 400. Commande inconnue : 503 pour permettre une relivraison. Échec de stockage : réponse d’erreur, jamais un acquittement de réussite.

L’idempotence repose sur la session Checkout, dont l’identifiant est unique dans `Order`, et sur la transition conditionnelle `Pending → Completed`. La modification du statut et l’ajout de `CreditTransaction` sont dans une seule transaction sérialisable. Deux événements distincts visant le même paiement ne doivent donc pas doubler les crédits. Les conflits de base peuvent provoquer un échec temporaire ; Stripe doit relivrer l’événement. Les futurs services qui débitent le solde devront respecter la même discipline transactionnelle.

Le forfait peut être modifié ou retiré après le lancement de Checkout : le webhook utilise le prix et les crédits conservés dans la commande. Une commande anonymisée après suppression du compte ne recrédite aucun utilisateur.

## Vérification avec Stripe

Installer la CLI Stripe, se connecter au compte de test, sélectionner le sandbox de `Stripe:SecretKey` (`stripe switch`, ou `stripe switch context` sur les anciennes versions de la CLI), en vérifiant qu’aucune variable `STRIPE_API_KEY` d’un autre sandbox n’est définie dans le terminal (elle passe avant ce choix), puis démarrer le transfert local. Après tout changement de sandbox, relancer l’écouteur et reprendre le secret affiché :

```bash
stripe listen --events checkout.session.completed,checkout.session.async_payment_succeeded,checkout.session.expired --forward-to https://localhost:7073/payments/stripe/webhook --skip-verify
```

`--skip-verify` sert uniquement au certificat HTTPS local de développement. Copier le secret de signature affiché par cette commande dans `Stripe:WebhookSecret`, puis redémarrer l’application.

Version d’API des événements transmis : par défaut, `stripe listen` utilise la version par défaut du compte Stripe, pas celle d’une destination configurée dans le Dashboard. Si elle n’appartient pas à la série `.endive` du SDK, l’application refuse chaque événement (400) même bien signé. Avant l’achat de test, lire la version annoncée au démarrage de `stripe listen`, ou lancer `stripe trigger checkout.session.completed` dans un second terminal avec `--print-json` sur l’écouteur et lire le champ `api_version` (cet événement n’est pas le test d’achat ; conclure d’après `api_version`, pas d’après le statut HTTP, qui dépend aussi du secret chargé). S’il n’est pas `.endive`, relancer avec `--latest`, seulement si la dernière version de Stripe appartient bien à cette série. Sinon, ne pas compter sur `stripe listen` : créer une destination de test avec `POST /v1/webhook_endpoints` (identifiant `we_…`), authentifié avec une clé du même sandbox que `Stripe:SecretKey` (la CLI doit viser ce même sandbox pour la relivraison), `api_version=2026-11-18.endive` et `enabled_events` = `checkout.session.completed`, `checkout.session.async_payment_succeeded`, `checkout.session.expired`, pointant vers `https://<tunnel>/payments/stripe/webhook`, mettre son propre secret `whsec_` dans `Stripe:WebhookSecret`, puis redémarrer l’application (le secret est lu au démarrage). Lancer l’application avec `dotnet run --project sleeptracker --launch-profile https` ; le tunnel doit viser `https://localhost:7073` (le port HTTP renvoie un 307, que Stripe traite comme un échec) en acceptant le certificat de développement, et ne transmettre que `POST /payments/stripe/webhook` : le serveur de développement et son compte de démonstration ne doivent pas devenir publics. Pour la relivraison sur ce parcours : `stripe events resend <evt_…> --webhook-endpoint=<we_…>` (sans ce paramètre, la CLI vise `stripe listen`), puis confirmer la seconde réponse 200 dans l’historique des livraisons de la destination avant de vérifier le solde. Supprimer la destination et fermer le tunnel après le test.

Effectuer un achat depuis une session Checkout créée par l’application. Utiliser la carte de test `4242 4242 4242 4242`, une date d’expiration future et un CVC de test. Vérifier :

1. Avant le paiement : commande `Pending`, aucun achat dans l’historique.
2. Après le webhook : commande `Completed`, une transaction `Purchase` de +30, solde précédent +30.
3. Relivrer le même événement avec les outils Stripe : aucun crédit supplémentaire. La nouvelle livraison doit avoir une signature récente ; ne pas rejouer une ancienne signature après sa période de validité.
4. Abandonner un autre Checkout : aucun crédit ; à l’expiration, commande `Canceled`.
5. Envoyer un corps modifié avec une ancienne signature : refus 400, aucun crédit.
6. Tester deux paiements rapprochés avec SQL Server : les deux achats doivent être comptés sans perte de solde, après les éventuelles relivraisons.

Un événement créé isolément avec `stripe trigger checkout.session.completed` n’est pas rattaché à une commande de l’application et retourne 503. Il ne remplace pas un achat depuis une session créée par `/Credits/Checkout`.

Les tests automatisés utilisent SQLite et des appels Stripe simulés. Ils vérifient aussi de vraies signatures HMAC via le SDK, le corps brut transmis par le contrôleur, les refus HTTP, le rejeu et le rollback du crédit. Ils ne remplacent pas le parcours réel avec Stripe et la vérification de concurrence sur SQL Server.

## Validation de l’issue #68 (2026-11-29)

Environnement : SDK `Stripe.net` 53.2.0, API `2026-11-18.endive`, application en `Development` sur la base SQL Server Docker, compte de démonstration du seeder.

### Vérifié sans compte Stripe

Webhook envoyé à l’application lancée (`POST /payments/stripe/webhook`), avec un secret `whsec_` de test passé en variable d’environnement `Stripe__WebhookSecret` pour cette seule exécution, et des signatures HMAC calculées localement :

| Cas | Réponse |
| --- | --- |
| Sans en-tête `Stripe-Signature` | 400 |
| Signature calculée avec un autre secret | 400 |
| Horodatage de plus de 5 minutes | 400 |
| Corps modifié après la signature | 400 |
| Version d’API d’une autre série (`2025-01-27.acacia`, `2024-06-20`) | 400 |
| Autre date de la même série (`2026-10-01.endive`) | acceptée (503 : session inconnue) |
| Événement `livemode=true` | 400 |
| Événement d’un autre type (`payment_intent.created`) | 200, sans effet |
| `checkout.session.completed` non payé | 200, sans effet |
| `checkout.session.completed` payé, session inconnue | 503 (relivraison) |
| Corps de plus de 1 Mio | 413 |

Page `/Credits` sans configuration Stripe : message « achats temporairement indisponibles », bouton d’achat désactivé, solde et historique affichés. Retour `?payment=canceled` : message de retour, solde inchangé. La suite automatisée (`PaymentServiceTests`, `PaymentsControllerTests`, `StripeCheckoutGatewayTests`) couvre aussi le crédit unique, le rejeu, l’expiration, le paiement incohérent et l’annulation de la transaction.

La série de version compte : `EventUtility.ConstructEvent` refuse un événement bien signé dont l’`api_version` appartient à une autre série que celle du SDK (`.endive`), mais accepte une autre date de la même série. Configurer quand même la destination webhook avec la version exacte du SDK, `2026-11-18.endive`, pour recevoir les objets dans le format attendu.

### Parcours réel avec Stripe (2026-11-30)

Sandbox de test du projet, CLI Stripe 1.55.15, `stripe listen` vers `https://localhost:7073/payments/stripe/webhook`, application lancée en HTTPS sur 7073, compte de démonstration (solde de départ : 7 crédits). `stripe listen` annonce l’API `2026-11-18.endive`, identique à celle du SDK.

| Cas | Résultat |
| --- | --- |
| Achat avec `4242 4242 4242 4242` | `checkout.session.completed` (payé, `amount_total=1000` en cents, soit 10 USD) → webhook 200 ; commande `Completed` ; une transaction `Purchase` +30 liée à la session ; solde 7 → 37 ; « Achat +30 » dans l’historique ; retour sur `/Credits?payment=returned`. |
| Relivraison du même événement (`stripe events resend`) | Seconde livraison reçue, 200 ; toujours une seule transaction pour la session ; solde 37. |
| Carte refusée `4000 0000 0000 0002` | Stripe affiche « Your card was declined » ; aucun webhook ; commande `Pending` ; solde inchangé. |
| Abandon (lien de retour de Checkout) | Retour sur `/Credits?payment=canceled` avec son message ; commande `Pending` ; solde inchangé. |
| Expiration de la session abandonnée (`stripe checkout sessions expire`) | `checkout.session.expired` → webhook 200 ; commande `Canceled` ; aucun crédit. |
| Expiration d’une session créée hors de l’application | 503 (commande inconnue), comme prévu. |

**Formulaire de paiement absent lors de l’audit : pas un défaut de l’application.** Dans le navigateur intégré à l’outil d’automatisation, la page Checkout reste entièrement blanche 10 à 20 secondes avant d’afficher le formulaire. Dans Chrome, le squelette de chargement apparaît aussitôt et le formulaire est prêt en moins de 3 secondes. La capture de l’audit a été prise pendant ce délai. Pour un test automatisé, attendre l’apparition du formulaire avant de conclure.

## Achat depuis React et Razor (issue #88, 2026-12-06)

Avant correctif, l’achat depuis `/app/credits` échouait toujours (« We could not open checkout ») : `POST /api/credits/checkout` répondait 500, car l’attribut `[Range]` de `CreateCreditCheckoutRequest` visait la propriété du record (`property:`) au lieu du paramètre de son constructeur, ce que MVC refuse à chaque liaison. L’attribut est maintenant sur le paramètre. `CreditsApiTests` passe par le vrai pipeline HTTP (corps JSON, validation, URL de retour React, commande `Pending`) : ces tests échouaient avant le correctif.

Parcours réel : sandbox de test du projet, CLI Stripe 1.55.15 (API `2026-11-18.endive`), `stripe listen` vers `http://localhost:5185/payments/stripe/webhook`, backend de la branche en développement sur 5185, Vite sur 5186 (ajouté à `IdentityServer:ReactOrigins`), compte `test-005` (solde de départ : 20).

| Cas | Résultat |
| --- | --- |
| Achat depuis `/app/credits` avec `4242 4242 4242 4242` | Checkout s’ouvre ; webhook 200 ; retour sur `/app/credits?payment=returned` ; solde 20 → 50. |
| Achat depuis `/Credits` (Razor) | Webhook 200 ; retour sur `/Credits?payment=returned` ; solde 50 → 80. |
| Relivraison du premier événement (`stripe events resend`) | 200 ; toujours une seule transaction `Purchase` par session ; solde 80. |

Si les achats reviennent sans crédit en local, comparer `Stripe:WebhookSecret` avec le secret affiché par `stripe listen --print-secret` : un secret d’un autre écouteur ou d’une autre destination fait refuser chaque événement (400).

Références : [exécution après paiement](https://docs.stripe.com/checkout/fulfillment.md?ui=full-page), [signatures et relivraisons](https://docs.stripe.com/events/manage-webhook-endpoints), [version d’API du SDK](https://github.com/stripe/stripe-dotnet/blob/v53.2.0/src/Stripe.net/Constants/ApiVersion.cs).
