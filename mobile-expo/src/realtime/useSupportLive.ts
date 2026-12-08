// src/realtime/useSupportLive.ts — notification en application (#108) : le hub /hubs/score (message « SupportUpdated »
// de #109) prévient quand une demande reçoit une réponse, est lue ailleurs ou est résolue. La notification ne contient
// aucun message : l'écran relit l'API. Sans connexion (réseau, serveur arrêté), les écrans se mettent à jour au prochain
// retour au premier plan.
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useEffect, useRef } from 'react'
import { getAccessToken } from '../api/apiFetch'
import { apiUrl } from '../config'

/** reason : « reply » (réponse du support), « read » (lue ailleurs) ou « resolved ». */
export interface TicketUpdate { ticketId: number; unread: number; reason: string }

export function useSupportLive(enabled: boolean, onUpdated: (update: TicketUpdate) => void): void {
  const handler = useRef(onUpdated)
  useEffect(() => { handler.current = onUpdated }, [onUpdated])

  useEffect(() => {
    if (!enabled) return
    const connection = new HubConnectionBuilder()
      .withUrl(`${apiUrl}/hubs/score`, { accessTokenFactory: async () => (await getAccessToken()) ?? '' })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()
    connection.on('SupportUpdated', (update: { requestId?: number; unread?: number; reason?: string }) => {
      if (Number.isInteger(update?.requestId))
        handler.current({ ticketId: update.requestId!, unread: update.unread ?? 0, reason: update.reason ?? '' })
    })
    connection.start().catch(() => { /* repli : relecture au retour au premier plan */ })
    return () => { void connection.stop().catch(() => {}) }
  }, [enabled])
}
