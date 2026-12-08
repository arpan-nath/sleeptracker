# SleepTrack mobile (Expo)

App React Native / Expo (SDK 58) de SleepTrack. Première fonctionnalité : les demandes d'assistance (#108), côté utilisateur.
Elle utilise l'API d'assistance de #109 (`/api/support`), la même connexion (Duende IdentityServer) et le même
hub SignalR (`/hubs/score`, message `SupportUpdated`) que le client React. Voir aussi
[documentation/application-mobile.md](../documentation/application-mobile.md).

## Démo sur n'importe quel PC (Expo Go)

Aucune adresse à modifier : l'app joint l'API sur le PC qui la sert (même adresse que Metro, port 5175), et le
backend accepte en développement le retour de connexion d'Expo Go (`exp://<adresse du PC>:<port>/--/callback`).

Prérequis sur le PC : .NET 10, Node.js, SQL Server local configuré comme pour le reste du projet.
Sur le téléphone : l'app **Expo Go** (Play Store ou App Store). Téléphone et PC sur le **même Wi-Fi**.

1. Backend, à l'écoute du réseau local. Dans Visual Studio : choisir le profil de lancement
   **« http (réseau + mobile) »** (liste à côté du bouton ▶), puis lancer. Il sert aussi le site React
   (`http://localhost:5175`), il n'y a donc qu'un seul backend à lancer. Ne pas prendre le profil `https` pour la démo
   mobile : il redirige le téléphone vers `https://…:7073`, qui n'écoute que sur le PC.
   Sans Visual Studio, la commande équivalente :
   ```powershell
   cd backend-dotnet/sleeptracker
   dotnet run --project sleeptracker --urls http://0.0.0.0:5175
   ```
   Au premier lancement, Windows demande d'ouvrir le port dans le pare-feu : accepter pour les **réseaux privés**.
   Si le Wi-Fi est marqué « public », passer le réseau en privé ou autoriser le port 5175 :
   ```powershell
   New-NetFirewallRule -DisplayName "SleepTrack API" -Direction Inbound -Protocol TCP -LocalPort 5175 -Action Allow
   ```
2. App :
   ```powershell
   cd mobile-expo
   npm install
   npx expo start
   ```
3. Scanner le code QR avec Expo Go (Android) ou l'appareil photo (iPhone), puis « Se connecter » avec un compte
   utilisateur. Sur Android, la page « Vous êtes connecté » s'affiche : toucher « Ouvrir l'app SleepTrack ».
   Sur iPhone, le retour dans l'app est automatique. Pour répondre, ouvrir l'administration (React : `/app/admin/support` ; Razor :
   `/Admin/Support`) avec un compte SuperAdmin ou AdminUtilisateur.

Si l'app affiche « La connexion n'a pas abouti » sur Android, fermer les onglets de Chrome restés ouverts
(une ancienne page « Vous êtes connecté » peut y rester), puis toucher de nouveau « Se connecter ».

### Si le Wi-Fi bloque les connexions entre appareils (réseau d'école)

**Émulateur Android sur le PC de présentation** (Android Studio, un appareil virtuel démarré) : à l'étape 2, taper
`a` dans le terminal de Metro. Si l'app ne trouve pas l'API, rediriger les ports puis rouvrir l'app :
```powershell
adb reverse tcp:8081 tcp:8081
adb reverse tcp:5175 tcp:5175
```
Puis, dans Expo Go, « Enter URL manually » : `exp://127.0.0.1:8081`. L'app joint alors Metro et l'API par
`127.0.0.1` (testé dans l'émulateur).

**Partage de connexion** : activer le point d'accès du téléphone et y connecter le PC ; le téléphone et le PC sont
alors sur le même réseau.

Le mode `npx expo start --tunnel` ne suffit pas : il relaie l'app, pas l'API.

## Adresse de l'API forcée

`mobile-expo/.env.local` (non versionné) prend le pas sur la détection automatique :
```
EXPO_PUBLIC_API_URL=http://192.168.1.20:5175
```

## Build de l'app

Un build (`npx expo run:android`, EAS) utilise l'adresse de retour `sleeptrack://callback`, déjà autorisée par le
client `sleeptrack-mobile`. L'adresse `exp://…` d'Expo Go n'est acceptée qu'en développement.

## Vérifications

```powershell
npm run typecheck
npm run lint
```
