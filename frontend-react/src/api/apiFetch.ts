// src/api/apiFetch.ts — appel commun à l'API (/api) : jeton d'accès, 401, erreurs ProblemDetails par champ.
// /api n'accepte que les jetons d'accès (issue #45) : src/auth/auth.ts branche le jeton avec setAccessTokenProvider
// (« Authorization: Bearer ») et la reconnexion avec setUnauthorizedHandler. publicApiFetch est réservé aux lectures
// publiques, sans jeton ni cookie.

/** Fournit le jeton d'accès courant, ou null sans jeton. */
export type AccessTokenProvider = () => Promise<string | null> | string | null

let accessTokenProvider: AccessTokenProvider = () => null

/** Accueil de l'administration du client (appRoutes.admin), sans dépendre du routeur. */
const adminRoute = `${import.meta.env.BASE_URL}admin`

export function setAccessTokenProvider(provider: AccessTokenProvider): void {
  accessTokenProvider = provider
}

export function getAccessToken(): Promise<string | null> {
  return Promise.resolve(accessTokenProvider())
}

/** Réaction à un 401 : par défaut la page de connexion de l'app, remplacée par la connexion OpenID Connect. */
let unauthorizedHandler: () => Promise<void> | void = () => {
  const returnUrl = window.location.pathname + window.location.search
  window.location.assign(`/Identity/Account/Login?ReturnUrl=${encodeURIComponent(returnUrl)}`)
}

export function setUnauthorizedHandler(handler: () => Promise<void> | void): void {
  unauthorizedHandler = handler
}

/**
 * Erreur renvoyée par l'API au format ProblemDetails (RFC 9457).
 * fieldErrors : messages localisés par champ JSON (400 et 422) ; codes : codes stables par champ (422),
 * à utiliser pour la logique plutôt que le texte.
 */
export class ApiError extends Error {
  readonly status: number
  readonly title: string | undefined
  readonly fieldErrors: Record<string, string[]>
  readonly codes: Record<string, string[]>

  constructor(status: number, problem: Partial<ProblemBody> = {}) {
    super(problem.title ?? `HTTP ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.title = problem.title
    this.fieldErrors = problem.errors ?? {}
    this.codes = problem.codes ?? {}
  }
}

interface ProblemBody {
  title: string
  status: number
  code?: string
  errors: Record<string, string[]>
  codes: Record<string, string[]>
}

async function readProblem(response: Response): Promise<Partial<ProblemBody>> {
  const type = response.headers.get('content-type') ?? ''
  if (!type.includes('json')) return {}
  try {
    return (await response.json()) as Partial<ProblemBody>
  } catch {
    return {}
  }
}

/**
 * Appelle l'API et renvoie le corps JSON. Sans jeton valide (401), lance la connexion et ne se résout jamais.
 * Toute autre erreur HTTP lève une ApiError ; une panne réseau lève l'erreur de fetch (TypeError).
 */
async function authorizedFetch(path: string, init: RequestInit, accept: string, withSession = false): Promise<Response> {
  const headers = new Headers(init.headers)
  headers.set('Accept', accept)
  // Langue des messages d'erreur de l'API : celle du client (posée sur <html lang> par I18nProvider).
  // Aucun cookie Razor n’est transmis : les deux interfaces gardent leur langue.
  if (!headers.has('Accept-Language') && document.documentElement.lang) {
    headers.set('Accept-Language', document.documentElement.lang)
  }
  if (init.body !== undefined && !(typeof FormData !== 'undefined' && init.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }
  const token = await getAccessToken()
  if (token) headers.set('Authorization', `Bearer ${token}`)

  // Les API utilisent uniquement le JWT, y compris pour les écritures et les PDF. Seul apiFetchWithSession joint aussi
  // le cookie de l'app (même origine), pour que le serveur puisse le renouveler.
  const response = await fetch(path, { ...init, headers, credentials: withSession ? 'same-origin' : 'omit' })

  if (response.status === 401) {
    void unauthorizedHandler()
    return new Promise<Response>(() => {})
  }
  // Ces API appartiennent exclusivement à l'espace usager. Un compte administratif
  // (y compris après un changement de rôles) doit quitter le client React. Le serveur
  // marque ce refus d'un en-tête : les autres 403 (ex. compte suspendu) restent des ApiError.
  if (response.status === 403 && response.headers.get('X-SleepTrack-Space') === 'admin') {
    // Administration du client React (issue #86) : on reste dans la même interface
    window.location.replace(adminRoute)
    return new Promise<Response>(() => {})
  }
  if (!response.ok) {
    const problem = await readProblem(response)
    if (response.status === 403 && problem.code === 'profile_incomplete') {
      window.location.replace('/app/profile')
      return new Promise<Response>(() => {})
    }
    throw new ApiError(response.status, problem)
  }
  return response
}

export async function apiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await authorizedFetch(path, init, 'application/json')
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

/**
 * Comme apiFetch, mais joint aussi le cookie de session de l'app (même origine) en plus du jeton. Réservé au changement
 * de mot de passe (issue #91) : le nouveau tampon de sécurité invalide le cookie, que seul le serveur peut renouveler
 * s'il le reçoit ; sans lui, la session de l'app (et donc le client au rechargement) serait fermée. L'accès reste
 * autorisé par le jeton : le cookie seul ne suffit jamais pour /api.
 */
export async function apiFetchWithSession<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await authorizedFetch(path, init, 'application/json', true)
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

/** Lecture authentifiée d'un fichier binaire (PDF) avec les mêmes règles 401/403 que l'API JSON. */
export async function apiBlobFetch(path: string, init: RequestInit = {}): Promise<Blob> {
  const response = await authorizedFetch(path, init, 'application/pdf')
  return response.blob()
}

/** Appelle une lecture publique sans identité de session et sans redirection vers la connexion sur 401. */
export async function publicApiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('Accept', 'application/json')
  if (!headers.has('Accept-Language') && document.documentElement.lang) {
    headers.set('Accept-Language', document.documentElement.lang)
  }

  const response = await fetch(path, { ...init, headers, credentials: 'omit' })
  if (!response.ok) throw new ApiError(response.status, await readProblem(response))
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

/**
 * Appelle une lecture publique en joignant le jeton d'accès s'il est en mémoire (pour connaître les j'aime et
 * commentaires du membre connecté), sans jamais déclencher de redirection sur 401.
 */
export async function optionalAuthApiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('Accept', 'application/json')
  if (!headers.has('Accept-Language') && document.documentElement.lang) {
    headers.set('Accept-Language', document.documentElement.lang)
  }
  const token = await getAccessToken()
  if (token) headers.set('Authorization', `Bearer ${token}`)

  const response = await fetch(path, { ...init, headers, credentials: 'omit' })
  if (!response.ok) throw new ApiError(response.status, await readProblem(response))
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}
