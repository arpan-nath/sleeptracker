// src/config.ts — adresse du serveur SleepTrack (ASP.NET Core : API, connexion Duende et hubs SignalR).
// Ordre : EXPO_PUBLIC_API_URL (fichier .env.local), sinon le poste qui sert l'app à Expo Go (hostUri de Metro, port
// de l'API 5175) : aucune adresse à changer quand on présente sur un autre PC. Voir README.md.
import Constants from 'expo-constants'

const API_PORT = 5175

function fromMetro(): string | null {
  // ex. « 192.168.2.133:8081 » : même poste que le backend en développement
  const host = Constants.expoConfig?.hostUri?.split(':')[0]
  return host ? `http://${host}:${API_PORT}` : null
}

const fromEnv = process.env.EXPO_PUBLIC_API_URL
const fromApp = (Constants.expoConfig?.extra as { apiUrl?: string } | undefined)?.apiUrl

export const apiUrl = (fromEnv || fromMetro() || fromApp || `http://localhost:${API_PORT}`).replace(/\/+$/, '')

/** Client OpenID Connect de l'app mobile, déclaré dans IdentityServerConfig (backend). */
export const clientId = 'sleeptrack-mobile'
export const scopes = ['openid', 'profile', 'offline_access', 'sleeptrack.api']
