// src/shell/accountAccess.ts — droits d'affichage du compte connecté (GET /api/account/access, issue #86) : menu du
// compte, passage entre l'espace usager et l'administration, sections de l'administration (comme _AdminLayout.cshtml).
// Une seule requête par chargement de l'app. Ce ne sont que des menus : chaque API refait ses contrôles.
import { useEffect, useState } from 'react'
import { apiFetch } from '../api/apiFetch'

export interface AdminSections {
  articles: boolean
  equipment: boolean
  users: boolean
  writerApplications: boolean
  audit: boolean
  /** Assistance (issue #109) : file du support */
  support: boolean
}

export interface AccountAccess {
  canAccessAdministration: boolean
  displayName: string
  isWriter: boolean
  hasUserSpace: boolean
  /** null : aucun rôle administratif */
  administration: AdminSections | null
}

let pending: Promise<AccountAccess> | null = null

function loadAccess(): Promise<AccountAccess> {
  pending ??= apiFetch<AccountAccess>('/api/account/access').catch((error: unknown) => {
    pending = null // nouvel essai au prochain écran
    throw error
  })
  return pending
}

/** Droits du compte, ou null pendant le chargement et après un échec (menus réduits). */
export function useAccountAccess(): AccountAccess | null {
  const [access, setAccess] = useState<AccountAccess | null>(null)
  useEffect(() => {
    let active = true
    loadAccess()
      .then((result) => { if (active) setAccess(result) })
      .catch(() => { /* menus réduits */ })
    return () => { active = false }
  }, [])
  return access
}
