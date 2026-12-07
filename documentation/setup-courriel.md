# Courriel en local (Mailpit) et configuration SMTP

L'app envoie ses courriels avec MailKit, par le serveur SMTP indiqué dans la section `Smtp` de la configuration. En développement, ce serveur est [Mailpit](https://mailpit.axllent.org/), lancé par `docker-compose.yml` : il reçoit les courriels de l'app et les affiche dans une boîte de réception web, sans jamais les livrer à quelqu'un.

Sans configuration SMTP, l'app démarre quand même. La console affiche alors au démarrage :

```
warn: sleeptracker.Services.Email.SmtpStatusLogger[0]
      Envoi de courriels désactivé : aucun serveur SMTP configuré (Smtp:Host). Aucun courriel ne sera envoyé. ...
```

et chaque tentative d'envoi retourne `Disabled` sans rien envoyer.

## 1. Démarrer Mailpit

Depuis la racine du dépôt :

```bash
docker compose up -d mailpit
```

(`docker compose up -d` démarre SQL Server et Mailpit ensemble.) `docker compose ps` doit montrer `sleeptracker-mailpit` avec le statut `Up`.

| Quoi | Adresse |
|---|---|
| Serveur SMTP (pour l'app) | `localhost:1025`, sans chiffrement ni authentification |
| Boîte de réception | <http://localhost:8025> |

Les deux ports ne sont ouverts que sur le poste (`127.0.0.1`). Les courriels sont gardés dans le conteneur et disparaissent quand il est supprimé (`docker compose down`).

## 2. Brancher l'app sur Mailpit

Depuis `backend-dotnet/sleeptracker/` :

```bash
dotnet user-secrets set 'Smtp:Host' 'localhost' --project sleeptracker
dotnet user-secrets set 'Smtp:Port' '1025' --project sleeptracker
dotnet user-secrets set 'Smtp:Security' 'None' --project sleeptracker
```

Au lancement suivant (`dotnet run --project sleeptracker`), la console affiche :

```
info: sleeptracker.Services.Email.SmtpStatusLogger[0]
      Envoi de courriels activé : serveur SMTP localhost:1025 (None).
```

Pour désactiver de nouveau l'envoi : `dotnet user-secrets remove 'Smtp:Host' --project sleeptracker`.

## 3. Vérifier qu'un courriel arrive

Avec Mailpit démarré, le test d'intégration envoie un vrai courriel, avec un PDF en pièce jointe, et vérifie par l'API de Mailpit qu'il est arrivé. Depuis `backend-dotnet/sleeptracker/` :

```bash
dotnet test --filter "FullyQualifiedName~Courriel_avec_piece_jointe_arrive_dans_Mailpit"
```

Si Mailpit ne tourne pas, ce test est marqué « ignoré » au lieu d'échouer. Le test supprime son courriel à la fin. Pour voir un courriel dans <http://localhost:8025>, commenter le bloc de ménage à la fin du test.

## 4. Tester depuis React et Razor (issue #91)

Les deux clients utilisent les mêmes envois côté serveur. Avec Mailpit et `Smtp:*` configurés comme ci-dessus, vérifier :

| Envoi | Depuis React (<http://localhost:5173/app/>) | Depuis Razor (<http://localhost:5175>) |
|---|---|---|
| Rapport par courriel (PDF joint) | `/app/reports`, « Envoyer par courriel » (`POST /api/reports/{id}/email`) | `/Reports`, « Envoyer par courriel » |
| Résumé hebdomadaire | `/app/reports`, « Activer pour … » (`POST /api/reports/weekly-summary`) | `/Reports`, même bouton |
| Mot de passe oublié | Connexion ouverte depuis React, puis « Mot de passe oublié ? » | `/Identity/Account/ForgotPassword` |

- **Mot de passe oublié depuis React** : en développement, le lien s'ouvre sur l'origine de Vite (`http://localhost:5173`, autorisée par défaut dans `IdentityServer:ReactOrigins`), qui relaie `/Identity`, même si `PasswordReset:PublicBaseUrl` vise le backend. Une adresse publique (ex. un tunnel) reste toujours la base du lien ; le retour React n'est gardé que si elle figure dans `IdentityServer:ReactOrigins`. Il garde le retour React : après le nouveau mot de passe et la connexion, l'usager revient sur son écran React (voir [compte.md](compte.md)).
- **Résumé hebdomadaire** : la section n'apparaît, dans React comme dans Razor, que si le SMTP **et** `PasswordReset:PublicBaseUrl` sont configurés. Son lien mène à `/Reports` de cette adresse : en développement, la mettre sur le backend (`http://localhost:5175`), car Vite ne relaie pas les pages Razor. Le résumé part au démarrage de l'app puis toutes les heures, pour la dernière semaine complète qui a des scores, dans la langue préférée du compte.

## Paramètres

Le résumé hebdomadaire utilise aussi `PasswordReset:PublicBaseUrl` pour le lien vers Rapports. Lorsque cette adresse et le SMTP sont configurés, les usagers peuvent activer l’envoi depuis Rapports. Le résumé couvre la dernière semaine complète, du lundi au dimanche, et part à partir du lundi à 8 h dans le fuseau de l’usager si cette semaine contient des scores.

Section `Smtp`. Dans les user-secrets, les clés s'écrivent `Smtp:Host` ; en variables d'environnement (déploiement, conteneur), `Smtp__Host`. Une clé mal orthographiée (ex. `Smtp__Hots`) bloque le démarrage avec un message qui la nomme.

| Clé | Défaut | Rôle |
|---|---|---|
| `Host` | *(vide)* | Serveur SMTP. Vide : envoi désactivé. |
| `Port` | `587` | Port du serveur. |
| `Security` | `StartTls` | `None` (Mailpit), `StartTls`, `SslOnConnect` (port 465 en général), `Auto` ou `StartTlsWhenAvailable`. |
| `Username` / `Password` | *(vides)* | Compte SMTP, à fournir ensemble. Vides : aucune authentification. |
| `FromAddress` | `no-reply@sleeptracker.local` | Adresse d'expéditeur. À remplacer par une adresse du domaine d'envoi en déploiement. |
| `FromName` | `SleepTrack` | Nom d'expéditeur affiché. |
| `TimeoutSeconds` | `30` | Délai maximal de chaque opération SMTP. |

Quand `Host` est rempli, une adresse d'expéditeur invalide ou un `Username` sans `Password` (ou l'inverse) bloquent le démarrage.

Aucun mot de passe SMTP dans le dépôt, ni dans `appsettings*.json` ni dans `launchSettings.json` : user-secrets en local, variables d'environnement (ou gestionnaire de secrets de l'hébergeur) en déploiement.

## Utiliser l'envoi dans le code

Injecter `sleeptracker.Services.Email.IEmailSender` (et non l'`IEmailSender` d'`Microsoft.AspNetCore.Identity.UI.Services`, qui sert aux pages Identity par défaut et n'envoie rien) :

```csharp
var status = await emailSender.SendAsync(new EmailMessage(
    ToAddress: user.Email,
    Subject: objet,
    TextBody: texte,
    HtmlBody: html,                                                              // optionnel
    Attachments: [new EmailAttachment("rapport.pdf", "application/pdf", pdf)]), // optionnel
    cancellationToken);
```

| Statut | Signification |
|---|---|
| `Sent` | Le serveur SMTP a accepté le courriel. |
| `Disabled` | Aucun serveur SMTP configuré : rien n'a été envoyé. |
| `InvalidMessage` | Destinataire, objet ou pièce jointe invalide : rien n'a été envoyé. |
| `Failed` | Serveur injoignable ou courriel refusé. L'erreur est journalisée. |

`SendAsync` ne lève pas d'exception pour un problème SMTP : il faut lire le statut. Seule l'annulation (`OperationCanceledException`) est propagée. L'adresse du destinataire et le contenu ne sont jamais journalisés, seulement le `Message-Id`, le serveur et l'erreur.

Une connexion SMTP est ouverte pour chaque courriel. Pour ne pas faire attendre une requête HTTP, envoyer depuis une tâche en arrière-plan (issue #34).

## Dépannage

| Symptôme | Cause et solution |
|---|---|
| `Envoi de courriels désactivé` au démarrage | `Smtp:Host` n'est pas défini, ou l'app ne tourne pas en `Development` (les user-secrets ne sont lus qu'en `Development`). Vérifier avec `dotnet user-secrets list --project sleeptracker`. |
| `Envoi du courriel … impossible par localhost:1025` dans la console | Mailpit n'est pas démarré : `docker compose up -d mailpit`. |
| `The SMTP server does not support the STARTTLS extension` avec Mailpit | `Smtp:Security` n'est pas à `None` (le défaut `StartTls` exige un serveur chiffré). |
| `port is already allocated` sur 1025 ou 8025 | Un autre outil (ex. un autre Mailpit ou MailHog) utilise déjà le port. L'arrêter avant `docker compose up -d`. |
