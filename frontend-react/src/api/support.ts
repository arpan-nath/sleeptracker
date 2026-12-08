// src/api/support.ts — assistance (#109) : demandes de l'utilisateur (/api/support) et file du support
// (/api/admin/support). Statuts et sujets en toutes lettres (« Open », « Reports »), comme l'API.
import { apiFetch } from './apiFetch'

export type SupportTopic = 'Reports' | 'Credits' | 'Account' | 'Other'
export type SupportStatus = 'Open' | 'AwaitingUser' | 'Resolved'

export const supportTopics: SupportTopic[] = ['Reports', 'Credits', 'Account', 'Other']
export const supportStatuses: SupportStatus[] = ['Open', 'AwaitingUser', 'Resolved']

export interface SupportRequestSummary {
  id: number
  topic: SupportTopic
  status: SupportStatus
  createdAt: string
  updatedAt: string
  unread: boolean
  preview: string
  email: string | null
}

export interface SupportPage { requests: SupportRequestSummary[]; page: number; pageCount: number }

export interface SupportQueue extends SupportPage {
  status: SupportStatus
  openCount: number
  awaitingUserCount: number
  resolvedCount: number
}

export interface SupportReport { id: number; start: string; end: string }

export interface SupportMessage { id: number; fromSupport: boolean; body: string; createdAt: string; staffEmail: string | null }

export interface SupportThread {
  id: number
  userId: string
  email: string
  topic: SupportTopic
  status: SupportStatus
  createdAt: string
  resolvedAt: string | null
  reportId: number | null
  report: SupportReport | null
  messages: SupportMessage[]
}

export const maxSupportMessage = 2000

const mine = '/api/support'
const admin = '/api/admin/support'
const json = (body: unknown): RequestInit => ({
  method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body),
})

export const getMySupportRequests = (page = 1) => apiFetch<SupportPage>(`${mine}?page=${page}`)
export const getSupportUnread = () => apiFetch<{ unread: number }>(`${mine}/unread`)
export const getSupportReports = () => apiFetch<SupportReport[]>(`${mine}/reports`)
export const createSupportRequest = (topic: SupportTopic | '', body: string, reportId: number | null) =>
  apiFetch<{ id: number }>(mine, json({ topic: topic || null, body, reportId }))
export const getMySupportRequest = (id: number) => apiFetch<SupportThread>(`${mine}/${id}`)
export const replyToMySupportRequest = (id: number, body: string) => apiFetch<void>(`${mine}/${id}/messages`, json({ body }))
export const resolveMySupportRequest = (id: number) => apiFetch<void>(`${mine}/${id}/resolve`, { method: 'POST' })

export const getSupportQueue = (status: SupportStatus, page = 1) =>
  apiFetch<SupportQueue>(`${admin}?status=${status}&page=${page}`)
export const getSupportOpenCount = () => apiFetch<{ open: number }>(`${admin}/open`)
export const getSupportRequest = (id: number) => apiFetch<{ thread: SupportThread; self: boolean }>(`${admin}/${id}`)
export const replyToSupportRequest = (id: number, body: string) => apiFetch<void>(`${admin}/${id}/messages`, json({ body }))
export const resolveSupportRequest = (id: number) => apiFetch<void>(`${admin}/${id}/resolve`, { method: 'POST' })
