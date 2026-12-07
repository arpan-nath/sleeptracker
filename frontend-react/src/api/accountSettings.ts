// src/api/accountSettings.ts — réglages du compte (issue #86) : mot de passe, export et suppression
// (Controllers/Api/AccountSettingsApiController.cs, mêmes règles que les pages Identity Manage).
import { apiBlobFetch, apiFetch, apiFetchWithSession } from './apiFetch'

export interface ChangePassword {
  currentPassword: string
  newPassword: string
  confirmPassword: string
}

/** 404 si le compte n'a pas de mot de passe (rien à changer, comme la page Identity). */
export function getPasswordState(): Promise<{ hasPassword: boolean }> {
  return apiFetch('/api/account/password')
}

/** Le cookie de session est joint : le serveur le renouvelle, et l'usager reste connecté sur cet appareil. */
export function changePassword(input: ChangePassword): Promise<void> {
  return apiFetchWithSession<void>('/api/account/password', { method: 'PUT', body: JSON.stringify(input) })
}

/** Fichier JSON de toutes les données de l'utilisateur. */
export function downloadPersonalData(): Promise<Blob> {
  return apiBlobFetch('/api/account/personal-data')
}

/** Supprime le compte (mot de passe et confirmation exigés) ; la session de l'app est fermée par le serveur. */
export function deleteAccount(password: string, confirm: boolean): Promise<void> {
  return apiFetch<void>('/api/account/deletion', { method: 'POST', body: JSON.stringify({ password, confirm }) })
}
