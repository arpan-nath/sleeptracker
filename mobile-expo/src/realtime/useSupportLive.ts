// src/realtime/useSupportLive.ts — notification en application (#108) : le hub /hubs/support prévient quand une demande
// reçoit une réponse ou change de statut. La notification ne contient aucun message : l'écran relit l'API.
// Sans connexion (réseau, serveur arrêté), les écrans se mettent à jour au prochain retour au premier plan.
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useEffect, useRef } from 'react'
import { getAccessToken } from '../api/apiFetch'
import { apiUrl } from '../config'
import type { TicketStatus } from '../api/support'

export interface TicketUpdate { ticketId: number; status: TicketStatus; by: 'user' | 'support' }

export function useSupportLive(enabled: boolean, onUpdated: (update: TicketUpdate) => void): void {
  const handler = useRef(onUpdated)
  useEffect(() => { handler.current = onUpdated }, [onUpdated])

  useEffect(() => {
    if (!enabled) return
    const connection = new HubConnectionBuilder()
      .withUrl(`${apiUrl}/hubs/support`, { accessTokenFactory: async () => (await getAccessToken()) ?? '' })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()
    connection.on('SupportTicketUpdated', (update: TicketUpdate) => {
      if (Number.isInteger(update?.ticketId)) handler.current(update)
    })
    connection.start().catch(() => { /* repli : relecture au retour au premier plan */ })
    return () => { void connection.stop().catch(() => {}) }
  }, [enabled])
}
