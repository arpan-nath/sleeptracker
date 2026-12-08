// src/ui/topic.ts — libellé traduit du sujet d'une demande (Rapports, Crédits, Compte).
import type { TicketTopic } from '../api/support'
import type { MessageKey } from '../i18n/messages'

const keys: Record<TicketTopic, MessageKey> = { reports: 'topicReports', credits: 'topicCredits', account: 'topicAccount' }

export const topicKey = (topic: TicketTopic): MessageKey => keys[topic] ?? 'topicAccount'
