// src/ui/errors.ts — message à afficher pour une erreur d'API ou de réseau.
import { ApiError } from '../api/apiFetch'
import type { MessageKey } from '../i18n/messages'

export function errorMessage(error: unknown, t: (key: MessageKey) => string, fallback: MessageKey = 'loadFailed'): string {
  if (error instanceof ApiError) {
    if (error.isAdminSpace) return t('adminAccount')
    if (error.isProfileIncomplete) return t('profileIncomplete')
    if (error.status === 404) return t('notFound')
    return error.title ?? t(fallback)
  }
  if (error instanceof TypeError) return t('networkError')
  return t(fallback)
}
