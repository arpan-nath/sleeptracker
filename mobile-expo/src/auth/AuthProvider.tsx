// src/auth/AuthProvider.tsx — connexion de l'app mobile par Duende IdentityServer (#108) : authorization code + PKCE
// dans le navigateur du téléphone, retour par sleeptrack://callback (ou l'adresse exp:// d'Expo Go en développement).
// Le jeton d'accès reste en mémoire ; seul le jeton de rafraîchissement (usage unique) est gardé dans SecureStore.
// Les points de terminaison sont écrits à la main : la découverte automatique d'expo-auth-session exige https,
// alors que le serveur de développement est en http sur le réseau local.
import {
  exchangeCodeAsync, Prompt, refreshAsync, revokeAsync, TokenTypeHint, useAuthRequest,
  type DiscoveryDocument, type TokenResponse,
} from 'expo-auth-session'
import * as SecureStore from 'expo-secure-store'
import * as WebBrowser from 'expo-web-browser'
import Constants from 'expo-constants'
import { isRunningInExpoGo } from 'expo'
import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import { setAccessTokenProvider, setUnauthorizedHandler } from '../api/apiFetch'
import { apiUrl, clientId, scopes } from '../config'

WebBrowser.maybeCompleteAuthSession()

const REFRESH_KEY = 'st.refresh-token'

// Android : le serveur remplace le retour automatique par la page « Vous êtes connecté », dont le bouton rouvre
// l'app (les onglets intégrés de Chrome ignorent ce retour). iPhone : la session de connexion d'iOS l'intercepte.
export const discovery: DiscoveryDocument = {
  authorizationEndpoint: `${apiUrl}/connect/authorize`,
  tokenEndpoint: `${apiUrl}/connect/token`,
  revocationEndpoint: `${apiUrl}/connect/revocation`,
  endSessionEndpoint: `${apiUrl}/connect/endsession`,
}

// Expo Go ne reçoit que des liens exp://<adresse du PC>:<port>/--/… ; l'app installée reçoit sleeptrack://callback.
// makeRedirectUri renvoyait sleeptrack://callback même dans Expo Go (SDK 58 s'y déclare « bare ») : la connexion ne
// pouvait jamais revenir dans l'app. On construit donc l'adresse à partir du serveur Metro qui sert l'app.
const expoGoHost = isRunningInExpoGo() ? Constants.expoConfig?.hostUri : undefined
export const redirectUri = expoGoHost ? `exp://${expoGoHost}/--/callback` : 'sleeptrack://callback'

type Status = 'loading' | 'signedOut' | 'signedIn'
export type SignInError = 'failed' | 'unreachable' | null

interface Auth {
  status: Status
  error: SignInError
  busy: boolean
  signIn: () => Promise<void>
  signOut: () => Promise<void>
}

const AuthContext = createContext<Auth | null>(null)

interface Session { accessToken: string; expiresAt: number }

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<Status>('loading')
  const [error, setError] = useState<SignInError>(null)
  const [busy, setBusy] = useState(false)
  const session = useRef<Session | null>(null)
  const refreshing = useRef<Promise<string | null> | null>(null)

  const [request, , promptAsync] = useAuthRequest(
    { clientId, scopes, redirectUri, usePKCE: true, prompt: Prompt.Login },
    discovery,
  )

  const keep = useCallback(async (tokens: TokenResponse) => {
    session.current = {
      accessToken: tokens.accessToken,
      // Marge d'une minute : le jeton est renouvelé avant que l'API ne le refuse
      expiresAt: Date.now() + Math.max(0, (tokens.expiresIn ?? 3600) - 60) * 1000,
    }
    if (tokens.refreshToken) await SecureStore.setItemAsync(REFRESH_KEY, tokens.refreshToken)
  }, [])

  const forget = useCallback(async () => {
    session.current = null
    await SecureStore.deleteItemAsync(REFRESH_KEY).catch(() => {})
    setStatus('signedOut')
  }, [])

  /** Jeton valide, renouvelé au besoin ; null si la session est terminée. Un seul renouvellement à la fois. */
  const accessToken = useCallback(async (): Promise<string | null> => {
    if (session.current && session.current.expiresAt > Date.now()) return session.current.accessToken
    refreshing.current ??= (async () => {
      const refreshToken = await SecureStore.getItemAsync(REFRESH_KEY)
      if (!refreshToken) return null
      try {
        await keep(await refreshAsync({ clientId, refreshToken }, discovery))
        return session.current?.accessToken ?? null
      } catch (e) {
        // Serveur injoignable : on garde le jeton de rafraîchissement pour réessayer plus tard
        if (e instanceof TypeError) throw e
        await forget()
        return null
      }
    })().finally(() => { refreshing.current = null })
    return refreshing.current
  }, [forget, keep])

  // Au démarrage : session reprise grâce au jeton de rafraîchissement, sinon écran de connexion
  useEffect(() => {
    setAccessTokenProvider(accessToken)
    setUnauthorizedHandler(forget)
    accessToken()
      .then((token) => setStatus(token ? 'signedIn' : 'signedOut'))
      .catch(() => setStatus('signedOut'))
  }, [accessToken, forget])

  // Connexion dans le navigateur, puis échange du code contre les jetons (avec le vérificateur PKCE de la requête)
  const signIn = useCallback(async () => {
    if (!request?.codeVerifier) return
    setError(null)
    setBusy(true)
    try {
      const result = await promptAsync()
      if (result.type === 'success') {
        await keep(await exchangeCodeAsync(
          { clientId, code: result.params.code, redirectUri, extraParams: { code_verifier: request.codeVerifier } },
          discovery,
        ))
        setStatus('signedIn')
      } else if (result.type === 'error') {
        setError('failed')
      }
    } catch (e) {
      setError(e instanceof TypeError ? 'unreachable' : 'failed')
    } finally {
      setBusy(false)
    }
  }, [request, promptAsync, keep])

  const signOut = useCallback(async () => {
    const refreshToken = await SecureStore.getItemAsync(REFRESH_KEY)
    if (refreshToken) {
      await revokeAsync({ clientId, token: refreshToken, tokenTypeHint: TokenTypeHint.RefreshToken }, discovery).catch(() => {})
    }
    await forget()
  }, [forget])

  const value = useMemo<Auth>(
    () => ({ status, error, busy: busy || !request, signIn, signOut }),
    [status, error, busy, request, signIn, signOut],
  )
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): Auth {
  const value = useContext(AuthContext)
  if (!value) throw new Error('useAuth doit être appelé sous AuthProvider.')
  return value
}
