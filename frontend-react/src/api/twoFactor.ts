// src/api/twoFactor.ts — double authentification (issue #101) : Controllers/Api/TwoFactorApiController.cs, mêmes règles que
// les pages Identity Manage. Le cookie de session est joint (apiFetchWithSession) : le serveur le renouvelle quand le tampon
// de sécurité change (l'usager reste connecté) et lit le cookie « navigateur mémorisé ».
import { apiFetchWithSession } from './apiFetch'

export interface TwoFactorState {
  enabled: boolean
  recoveryCodesLeft: number
  /** Ce navigateur ne redemande pas de code à la connexion */
  machineRemembered: boolean
}

export interface AuthenticatorSetup {
  /** Clé à saisir dans l'application, par groupes de 4 */
  sharedKey: string
  /** QR code SVG généré par le serveur */
  qrSvg: string
}

/** Codes affichés une seule fois ; null à une réactivation (les anciens restent valides). */
export interface RecoveryCodes {
  recoveryCodes: string[] | null
}

const endpoint = '/api/account/two-factor'
const post = <T>(path: string, body?: unknown) =>
  apiFetchWithSession<T>(endpoint + path, { method: 'POST', body: body === undefined ? undefined : JSON.stringify(body) })

export const getTwoFactor = () => apiFetchWithSession<TwoFactorState>(endpoint)
export const getAuthenticatorSetup = () => apiFetchWithSession<AuthenticatorSetup>(`${endpoint}/authenticator`)
export const enableTwoFactor = (code: string) => post<RecoveryCodes>('/enable', { code })
export const newRecoveryCodes = () => post<RecoveryCodes>('/recovery-codes')
export const disableTwoFactor = () => post<void>('/disable')
export const resetAuthenticator = () => post<void>('/reset')
export const forgetBrowser = () => post<void>('/forget-browser')
