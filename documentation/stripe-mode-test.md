# Paiements Stripe en mode test

Le backend de l’issue #36 crée une session Stripe Checkout à partir d’un `CreditPackage` actif. Le forfait initial contient 30 crédits pour 10 USD. Le serveur enregistre le prix et les crédits dans `Order`, puis retourne l’URL de Checkout. Seul un webhook signé confirmant un paiement peut ajouter les crédits.

## Configuration locale

Depuis `backend-dotnet/sleeptracker/`, configurer les valeurs suivantes dans les user-secrets du projet `sleeptracker` :

| Clé | Valeur à fournir |
| --- | --- |
| `Stripe:SecretKey` | Clé secrète de test du compte Stripe, préfixe `sk_test_` ou `rk_test_`. |
| `Stripe:WebhookSecret` | Secret de signature `whsec_…` fourni par le listener local ou par la destination webhook. |
| `Stripe:SuccessUrl` | URL absolue d’une page de retour existante, par exemple `https://localhost:7073/Credits?payment=returned`. |
| `Stripe:CancelUrl` | URL absolue de retour après abandon, par exemple `https://localhost:7073/Credits?payment=canceled`. |

Utiliser `dotnet user-secrets set <clé> <valeur> --project sleeptracker`. Ne pas mettre les secrets dans `appsettings.json`, les logs ou le dépôt. En environnement hébergé, utiliser les variables `Stripe__SecretKey`, `Stripe__WebhookSecret`, `Stripe__SuccessUrl` et `Stripe__CancelUrl`.

Les URL de retour sont configurées côté serveur. HTTPS est exigé, sauf HTTP sur l’adresse de boucle locale. Les clés réelles et les événements `livemode=true` sont refusés par cette intégration de test. Le reste de l’application fonctionne sans configuration Stripe ; les endpoints de paiement renvoient alors 503 lorsqu’ils ont besoin d’une valeur manquante.

Le SDK installé est `Stripe.net` 53.2.0, associé à l’API `2026-11-18.endive`. Configurer la destination webhook avec cette version. Une incompatibilité de version peut produire un refus 400, même si la signature est valide. Vérifier cette version lors d’une mise à jour du SDK.

La migration `RetireContrainteTypeCredit` retire seulement `CK_CreditTransaction_Type`. Elle est appliquée au prochain démarrage en développement par le mécanisme de migration existant. Pour l’appliquer explicitement :

```bash
dotnet ef database update --project sleeptracker
```

Le retour arrière rétablit la liste de types 0, 1 et 2 : il échouera si de nouveaux types ont été enregistrés entre-temps.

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

Installer la CLI Stripe, se connecter au compte de test, puis démarrer le transfert local :

```bash
stripe listen --events checkout.session.completed,checkout.session.async_payment_succeeded,checkout.session.expired --forward-to https://localhost:7073/payments/stripe/webhook --skip-verify
```

`--skip-verify` sert uniquement au certificat HTTPS local de développement. Copier le secret de signature affiché par cette commande dans `Stripe:WebhookSecret`, puis redémarrer l’application.

Effectuer un achat depuis une session Checkout créée par l’application. Utiliser la carte de test `4242 4242 4242 4242`, une date d’expiration future et un CVC de test. Vérifier :

1. Avant le paiement : commande `Pending`, aucun achat dans l’historique.
2. Après le webhook : commande `Completed`, une transaction `Purchase` de +30, solde précédent +30.
3. Relivrer le même événement avec les outils Stripe : aucun crédit supplémentaire. La nouvelle livraison doit avoir une signature récente ; ne pas rejouer une ancienne signature après sa période de validité.
4. Abandonner un autre Checkout : aucun crédit ; à l’expiration, commande `Canceled`.
5. Envoyer un corps modifié avec une ancienne signature : refus 400, aucun crédit.
6. Tester deux paiements rapprochés avec SQL Server : les deux achats doivent être comptés sans perte de solde, après les éventuelles relivraisons.

Un événement créé isolément avec `stripe trigger checkout.session.completed` n’est pas rattaché à une commande de l’application et retourne 503. Il ne remplace pas un achat depuis une session créée par `/Credits/Checkout`.

Les tests automatisés utilisent SQLite et des appels Stripe simulés. Ils vérifient aussi de vraies signatures HMAC via le SDK, le corps brut transmis par le contrôleur, les refus HTTP, le rejeu et le rollback du crédit. Ils ne remplacent pas le parcours réel avec Stripe et la vérification de concurrence sur SQL Server.

Références : [exécution après paiement](https://docs.stripe.com/checkout/fulfillment.md?ui=full-page), [signatures et relivraisons](https://docs.stripe.com/events/manage-webhook-endpoints), [version d’API du SDK](https://github.com/stripe/stripe-dotnet/blob/v53.2.0/src/Stripe.net/Constants/ApiVersion.cs).
