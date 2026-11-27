// src/api/apiFetch.ts — appel commun à l'API (/api) : jeton d'accès, 401, erreurs ProblemDetails par champ.
// Aujourd'hui la session est le cookie Identity (même origine grâce au proxy Vite). Le jeton JWT de l'issue #45
// se branche avec setAccessTokenProvider : apiFetch l'ajoute alors en « Authorization: Bearer ».

/** Fournit le jeton d'accès courant, ou null sans jeton (session par cookie). */
export type AccessTokenProvider = () => Promise<string | null> | string | null

let accessTokenProvider: AccessTokenProvider = () => null

export function setAccessTokenProvider(provider: AccessTokenProvider): void {
  accessTokenProvider = provider
}

export function getAccessToken(): Promise<string | null> {
  return Promise.resolve(accessTokenProvider())
}

/** Page de connexion de l'app ; on y revient sur la page courante une fois connecté. */
export function loginUrl(returnUrl = window.location.pathname + window.location.search): string {
  return `/Identity/Account/Login?ReturnUrl=${encodeURIComponent(returnUrl)}`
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
 * Appelle l'API et renvoie le corps JSON. Sans session (401), redirige vers la connexion et ne se résout jamais.
 * Toute autre erreur HTTP lève une ApiError ; une panne réseau lève l'erreur de fetch (TypeError).
 */
export async function apiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('Accept', 'application/json')
  if (init.body !== undefined && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json')
  const token = await getAccessToken()
  if (token) headers.set('Authorization', `Bearer ${token}`)

  const response = await fetch(path, { ...init, headers, credentials: 'same-origin' })

  if (response.status === 401) {
    window.location.assign(loginUrl())
    return new Promise<T>(() => {})
  }
  if (!response.ok) throw new ApiError(response.status, await readProblem(response))
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}
