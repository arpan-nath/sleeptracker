// src/api/support.ts — messagerie de support (#108), mêmes routes que celles prévues pour le client React.
import { apiFetch } from './apiFetch'

export type TicketStatus = 'open' | 'waiting-for-user' | 'resolved'

export type TicketTopic = 'reports' | 'credits' | 'account'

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
  description: string
  status: TicketStatus
  createdAt: string
  resolvedAt: string | null
  report: ReportRef | null
  messages: TicketMessage[]
  canReply: boolean
}

export interface SupportOptions { reports: ReportRef[]; topics: TicketTopic[]; maxBodyLength: number }

export interface NewTicket { topic: TicketTopic | null; description: string; reportId: number | null }

const base = '/api/support'

export const supportApi = {
  list: () => apiFetch<TicketSummary[]>(`${base}/tickets`),
  get: (id: number) => apiFetch<TicketDetail>(`${base}/tickets/${id}`),
  options: () => apiFetch<SupportOptions>(`${base}/options`),
  unread: () => apiFetch<{ count: number }>(`${base}/unread`),
  create: (ticket: NewTicket) =>
    apiFetch<{ id: number }>(`${base}/tickets`, { method: 'POST', body: JSON.stringify(ticket) }),
  reply: (id: number, body: string) =>
    apiFetch<void>(`${base}/tickets/${id}/messages`, { method: 'POST', body: JSON.stringify({ body }) }),
  resolve: (id: number) => apiFetch<void>(`${base}/tickets/${id}/resolve`, { method: 'POST' }),
}
