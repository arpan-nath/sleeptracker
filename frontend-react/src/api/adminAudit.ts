// Journal administratif : la portée, les filtres et la pagination restent calculés par le serveur.
import { apiFetch } from './apiFetch'
import type { Language } from '../i18n/messages'
import type { AuditEntry } from './admin'

export interface AuditOption { value: string; label: string }
export interface AuditOptions {
  canViewAllCategories: boolean
  roles: string[]
  categories: AuditOption[]
  actions: AuditOption[]
  eventTypes: AuditOption[]
}
export interface AuditPage {
  entries: AuditEntry[]
  canViewAllCategories: boolean
  search: string
  page: number
  pageCount: number
  total: number
}
// Le JWT suffit : ne pas envoyer le cookie de culture Razor qui prendrait priorité sur la langue React.
const request = (lang: Language): RequestInit => ({ credentials: 'omit', headers: { 'Accept-Language': lang } })
export const getAuditOptions = (lang: Language) => apiFetch<AuditOptions>('/api/admin/audit/options', request(lang))
export const getAuditPage = (search: string, lang: Language) => apiFetch<AuditPage>('/api/admin/audit' + search, request(lang))
