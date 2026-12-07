// src/auth/auth.ts — connexion du client React par Duende IdentityServer (issue #45) : authorization code + PKCE.
// Le jeton d'accès reste en mémoire (jamais dans localStorage) ; après un rechargement, la session de l'app
// (cookie de la page de connexion) en redonne un sans redemander le mot de passe.
// Même origine que l'app ASP.NET (proxy Vite en développement) : l'émetteur des jetons est cette origine.
import { InMemoryWebStorage, UserManager, WebStorageStateStore } from 'oidc-client-ts'
import { setAccessTokenProvider, setUnauthorizedHandler } from '../api/apiFetch'

const origin = window.location.origin
const base = import.meta.env.BASE_URL // « /app/ »
const callbackPath = `${base}callback`

export const userManager = new UserManager({
  authority: origin,
  client_id: 'sleeptrack-react',
  redirect_uri: `${origin}${callbackPath}`,
  post_logout_redirect_uri: `${origin}${base}home`,
  response_type: 'code',
  scope: 'openid profile sleeptrack.api',
  userStore: new WebStorageStateStore({ store: new InMemoryWebStorage() }),
  loadUserInfo: false,
  monitorSession: false,
  automaticSilentRenew: false,
})

/** Part vers la page de connexion de l'app ; on revient ensuite sur la page courante. */
export function signIn(): Promise<void> {
  return userManager.signinRedirect({ state: window.location.pathname + window.location.search })
}

/**
 * Déconnexion (issue #86) : oublie le jeton du client, puis termine la session de l'app chez IdentityServer.
 * La page de déconnexion de l'app demande une confirmation (elle ne déconnecte que sur un POST) puis revient à l'accueil.
 */
export function signOut(): Promise<void> {
  return userManager.signoutRedirect()
}

/**
 * Au démarrage : termine la connexion au retour de /app/callback, ou vérifie qu'un jeton valide est en mémoire.
 * Renvoie false quand la redirection vers la connexion est lancée (rien à afficher).
 */
export async function ensureSignedIn(): Promise<boolean> {
  if (window.location.pathname === callbackPath) {
    const user = await userManager.signinRedirectCallback()
    // Retour sur la page demandée, seulement sous /app/ (pas de redirection ouverte)
    const back = typeof user.state === 'string' && user.state.startsWith(base) && user.state !== callbackPath ? user.state : base
    window.history.replaceState(null, '', back)
    return true
  }
  const user = await userManager.getUser()
  if (user && !user.expired) return true
  await signIn()
  return false
}

setAccessTokenProvider(async () => {
  const user = await userManager.getUser()
  return user && !user.expired ? user.access_token : null
})
// 401 de l'API (jeton expiré ou révoqué) : nouvelle connexion
setUnauthorizedHandler(signIn)
