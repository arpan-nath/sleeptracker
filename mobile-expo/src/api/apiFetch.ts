// src/api/apiFetch.ts — appel commun à l'API SleepTrack, comme dans le client React : jeton d'accès, langue des
// messages, erreurs ProblemDetails par champ. Un 401 termine la session (retour à l'écran de connexion).
import { apiUrl } from '../config'
import { currentLanguage } from '../i18n/i18n'

type TokenProvider = () => Promise<string | null>
let tokenProvider: TokenProvider = async () => null
let unauthorizedHandler: () => void | Promise<void> = () => {}

export function setAccessTokenProvider(provider: TokenProvider): void { tokenProvider = provider }
export function setUnauthorizedHandler(handler: () => void | Promise<void>): void { unauthorizedHandler = handler }
export function getAccessToken(): Promise<string | null> { return tokenProvider() }

/** Erreur ProblemDetails (RFC 9457) : messages localisés par champ et codes stables pour la logique. */
export class ApiError extends Error {
  readonly status: number
  readonly title: string | undefined
  readonly code: string | undefined
  readonly space: string | null
  readonly fieldErrors: Record<string, string[]>
  readonly codes: Record<string, string[]>

  constructor(status: number, problem: Partial<ProblemBody>, space: string | null = null) {
    super(problem.title ?? `HTTP ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.title = problem.title
    this.code = problem.code
    this.space = space
    this.fieldErrors = problem.errors ?? {}
    this.codes = problem.codes ?? {}
  }

  /** Compte administratif sans espace usager : l'app mobile ne lui est pas destinée. */
  get isAdminSpace(): boolean { return this.status === 403 && this.space === 'admin' }
  get isProfileIncomplete(): boolean { return this.status === 403 && this.code === 'profile_incomplete' }
}

interface ProblemBody {
  title: string
  code: string
  errors: Record<string, string[]>
  codes: Record<string, string[]>
}

export async function apiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('Accept', 'application/json')
  headers.set('Accept-Language', currentLanguage)
  if (init.body !== undefined) headers.set('Content-Type', 'application/json')
  const token = await getAccessToken()
  if (token) headers.set('Authorization', `Bearer ${token}`)

  const response = await fetch(`${apiUrl}${path}`, { ...init, headers, credentials: 'omit' })
  if (response.status === 401) {
    await unauthorizedHandler()
    throw new ApiError(401, {})
  }
  if (!response.ok) {
    let problem: Partial<ProblemBody> = {}
    if ((response.headers.get('content-type') ?? '').includes('json')) {
      problem = (await response.json().catch(() => ({}))) as Partial<ProblemBody>
    }
    throw new ApiError(response.status, problem, response.headers.get('X-SleepTrack-Space'))
  }
  if (response.status === 204 || response.status === 202) return undefined as T
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}
