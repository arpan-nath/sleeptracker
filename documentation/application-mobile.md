# Application mobile (Expo) — demandes d'assistance (#108)

L'app `mobile-expo/` (React Native, Expo SDK 58) donne à l'utilisateur ses demandes d'assistance sur téléphone :
liste, nouvelle demande (sujet, description, rapport joint facultatif), conversation, résolution. Le backend et
l'administration sont ceux de l'issue #109 : l'app n'ajoute aucune API ni table.

## API utilisées (#109)

| Méthode | Route | Usage dans l'app |
|---|---|---|
| GET | `/api/support?page=` | Liste « Mes demandes » (5 pages au plus) |
| GET | `/api/support/unread` | Compteur de réponses non lues |
| GET | `/api/support/reports` | Rapports proposés à la création |
| POST | `/api/support` | `{ topic, body, reportId? }` ; sujets `Reports`, `Credits`, `Account`, `Other` |
| GET | `/api/support/{id}` | Conversation (le premier message est la description) |
| POST | `/api/support/{id}/messages` | Réponse de l'utilisateur (2000 caractères au plus) |
| POST | `/api/support/{id}/resolve` | Marquer résolue |

`mobile-expo/src/api/support.ts` traduit ces réponses dans la forme utilisée par les écrans. Avis en direct : hub
`/hubs/score`, message `SupportUpdated` (`{ requestId, unread, reason }`) ; l'écran relit alors l'API. Sans
connexion SignalR, l'app relit au retour au premier plan.

## Connexion

Client Duende `sleeptrack-mobile` (`IdentityServerConfig`) : code + PKCE, client public, jeton de rafraîchissement
à usage unique (14 jours glissants, 30 jours au plus) gardé dans SecureStore. Adresse de retour
`sleeptrack://callback` (build de l'app) ; adresses supplémentaires possibles : `IdentityServer:MobileRedirectUris`.

- **Expo Go** : l'app construit son adresse de retour à partir du serveur Metro (`exp://<hostUri>/--/callback`), car
  `makeRedirectUri` y renvoie `sleeptrack://callback`, qu'Expo Go ne sait pas ouvrir. En **développement seulement**,
  `ExpoGoRedirectUriValidator` accepte ces adresses.
- **Android** : les onglets intégrés (Chrome Custom Tabs) ignorent la redirection finale vers l'app. Le middleware
  `NativeAppReturn` la remplace, pour les navigateurs Android seulement, par la page
  `/Identity/Account/ReturnToApp` (« Vous êtes connecté »), dont le bouton est un lien `intent://` vers Expo Go ou
  l'app installée. Seules les adresses de retour du client mobile sont acceptées.
- **iPhone** : redirection directe, interceptée par la session de connexion d'iOS (non vérifié sur un vrai iPhone).

## Lancer la démo

Profil Visual Studio `http (réseau + mobile)` (http://0.0.0.0:5175), puis `npx expo start` dans `mobile-expo/`. Le
profil `https` redirige le téléphone vers le port 7073, qui n'écoute que sur le PC. Détails : `mobile-expo/README.md`.

## Tests

`sleeptracker.Tests/Identity/` : `MobileClientTests` (code + PKCE, retour iPhone et Android, jeton à usage unique,
adresse inconnue refusée), `NativeAppReturnTests`, `ExpoGoRedirectUriValidatorTests`.
