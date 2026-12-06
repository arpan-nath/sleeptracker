import { apiBlobFetch, apiFetch } from './apiFetch'
import type { Language } from '../i18n/messages'

export const applicationStatuses = ['Pending', 'Accepted', 'Rejected'] as const
export interface WriterApplication {
  id: number; userId: string; email: string; motivation: string; status: number
  submittedAt: string; decidedAt: string | null; rejectionReason: string | null; rank: number
}
export interface ApplicationPage { applications: WriterApplication[]; page: number; pageCount: number; search: string; status: number | null }
export interface ApplicationDetails { application: WriterApplication; self: boolean }
const root = '/api/admin/writer-applications'
// La langue React est indépendante du cookie de culture Razor ; toutes ces API utilisent le JWT.
const request = (lang: Language): RequestInit => ({ credentials: 'omit', headers: { 'Accept-Language': lang } })
export const getApplications = (search: string, lang: Language) => apiFetch<ApplicationPage>(root + search, request(lang))
export const getApplication = (id: number, lang: Language) => apiFetch<ApplicationDetails>(`${root}/${id}`, request(lang))
export const getApplicationCv = (id: number, lang: Language) => apiBlobFetch(`${root}/${id}/cv`, request(lang))
export const decideApplication = (id: number, accepted: boolean, reason: string, lang: Language) =>
  apiFetch<{ alreadyDecided: boolean }>(`${root}/${id}/decision`, { ...request(lang), method: 'POST', body: JSON.stringify({ accepted, reason }) })
