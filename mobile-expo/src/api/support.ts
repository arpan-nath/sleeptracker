// src/api/support.ts — assistance (#108) : l'app mobile utilise l'API des demandes d'assistance de #109
// (/api/support), la même que le client React. Ce fichier traduit ses réponses dans la forme qu'utilisent les écrans.
import { ApiError, apiFetch } from './apiFetch'

export type TicketStatus = 'open' | 'waiting-for-user' | 'resolved'

export type TicketTopic = 'reports' | 'credits' | 'account' | 'other'

export interface ReportRef { id: number; dateRangeStart: string; dateRangeEnd: string }

export interface TicketSummary {
  id: number
  topic: TicketTopic
  excerpt: string
  status: TicketStatus
  createdAt: string
  lastActivityAt: string
  unread: boolean
}

export interface TicketMessage { id: number; fromSupport: boolean; body: string; createdAt: string }

export interface TicketDetail {
  id: number
  topic: TicketTopic
  /** Premier message de la demande. */
  description: string
  status: TicketStatus
  createdAt: string
  resolvedAt: string | null
  report: ReportRef | null
  /** Échanges qui suivent la description. */
  messages: TicketMessage[]
  canReply: boolean
}

export interface SupportOptions { reports: ReportRef[]; topics: TicketTopic[]; maxBodyLength: number }

export interface NewTicket { topic: TicketTopic | null; description: string; reportId: number | null }

// Forme de l'API (noms d'énumérations en toutes lettres : « Open », « Reports »)
type ApiTopic = 'Reports' | 'Credits' | 'Account' | 'Other'
type ApiStatus = 'Open' | 'AwaitingUser' | 'Resolved'
interface ApiReport { id: number; start: string; end: string }
interface ApiSummary { id: number; topic: ApiTopic; status: ApiStatus; createdAt: string; updatedAt: string; unread: boolean; preview: string }
interface ApiPage { requests: ApiSummary[]; page: number; pageCount: number }
interface ApiThread {
  id: number; topic: ApiTopic; status: ApiStatus; createdAt: string; resolvedAt: string | null
  report: ApiReport | null; messages: TicketMessage[]
}

const topics: Record<ApiTopic, TicketTopic> = { Reports: 'reports', Credits: 'credits', Account: 'account', Other: 'other' }
const apiTopics: Record<TicketTopic, ApiTopic> = { reports: 'Reports', credits: 'Credits', account: 'Account', other: 'Other' }
const statuses: Record<ApiStatus, TicketStatus> = { Open: 'open', AwaitingUser: 'waiting-for-user', Resolved: 'resolved' }

/** Même limite que le serveur (SupportService.MaxBodyLength). */
const maxBodyLength = 2000
/** Pages relues au plus pour la liste (l'API pagine). */
const maxPages = 5

const report = (r: ApiReport): ReportRef => ({ id: r.id, dateRangeStart: r.start, dateRangeEnd: r.end })

const summary = (r: ApiSummary): TicketSummary => ({
  id: r.id, topic: topics[r.topic] ?? 'other', excerpt: r.preview, status: statuses[r.status] ?? 'open',
  createdAt: r.createdAt, lastActivityAt: r.updatedAt, unread: r.unread,
})

const detail = (t: ApiThread): TicketDetail => {
  const [first, ...rest] = t.messages
  const status = statuses[t.status] ?? 'open'
  return {
    id: t.id, topic: topics[t.topic] ?? 'other', description: first?.body ?? '', status,
    createdAt: t.createdAt, resolvedAt: t.resolvedAt, report: t.report ? report(t.report) : null,
    messages: rest, canReply: status !== 'resolved',
  }
}

const base = '/api/support'
const post = (body: unknown): RequestInit => ({ method: 'POST', body: JSON.stringify(body) })

async function list(): Promise<TicketSummary[]> {
  const first = await apiFetch<ApiPage>(`${base}?page=1`)
  const pages = [first]
  for (let page = 2; page <= Math.min(first.pageCount, maxPages); page++) pages.push(await apiFetch<ApiPage>(`${base}?page=${page}`))
  return pages.flatMap((p) => p.requests.map(summary))
}

async function create(ticket: NewTicket): Promise<{ id: number }> {
  try {
    return await apiFetch<{ id: number }>(base, post({
      topic: ticket.topic ? apiTopics[ticket.topic] : null, body: ticket.description, reportId: ticket.reportId,
    }))
  } catch (e) {
    // Le champ s'appelle « body » dans l'API, « description » dans le formulaire
    if (e instanceof ApiError && e.fieldErrors.body) {
      e.fieldErrors.description = e.fieldErrors.body
      delete e.fieldErrors.body
    }
    throw e
  }
}

export const supportApi = {
  list,
  get: async (id: number) => detail(await apiFetch<ApiThread>(`${base}/${id}`)),
  options: async (): Promise<SupportOptions> => ({
    reports: (await apiFetch<ApiReport[]>(`${base}/reports`)).map(report),
    topics: ['reports', 'credits', 'account', 'other'],
    maxBodyLength,
  }),
  unread: async () => ({ count: (await apiFetch<{ unread: number }>(`${base}/unread`)).unread }),
  create,
  reply: (id: number, body: string) => apiFetch<void>(`${base}/${id}/messages`, post({ body })),
  resolve: (id: number) => apiFetch<void>(`${base}/${id}/resolve`, { method: 'POST' }),
}
