// src/shell/supportUnread.ts — assistance (#109) : nombre de demandes avec une réponse du support non lue, partagé par
// le menu du compte et la navigation « Mon compte », et avis en temps réel (hub /hubs/score, « SupportUpdated »).
// Une seule requête et une seule connexion pour toute l'app, ouvertes tant qu'un composant les utilise. Sans SignalR,
// le compteur est relu à chaque ouverture d'un écran de l'assistance.
import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr'
import { useEffect, useRef, useSyncExternalStore } from 'react'
import { getAccessToken } from '../api/apiFetch'
import { getSupportUnread } from '../api/support'

/** reason : « reply » (nouvelle réponse du support), « read » (lue dans un autre onglet) ou « resolved ». */
export interface SupportUpdate { requestId: number; unread: number; reason: 'reply' | 'read' | 'resolved' }

let unread = 0
// Avis SignalR reçus : une relecture HTTP partie avant le dernier avis ne remet pas une valeur périmée
let updates = 0
const listeners = new Set<() => void>()
const updateListeners = new Set<(update: SupportUpdate) => void>()
let users = 0
let connection: HubConnection | null = null

export function setSupportUnread(value: number): void {
  if (!Number.isInteger(value) || value < 0 || value === unread) return
  unread = value
  listeners.forEach((listener) => listener())
}

/** Relit le compteur (après la lecture d'un fil, par exemple). */
export function refreshSupportUnread(): void {
  const startedAt = updates
  getSupportUnread()
    .then((result) => { if (updates === startedAt) setSupportUnread(result.unread) })
    .catch(() => { /* compteur inchangé */ })
}

function connect(): void {
  connection = new HubConnectionBuilder()
    .withUrl('/hubs/score', { accessTokenFactory: async () => (await getAccessToken()) ?? '' })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build()
  connection.on('SupportUpdated', (update: SupportUpdate) => {
    if (!Number.isInteger(update?.requestId) || !Number.isInteger(update?.unread)) return
    updates += 1
    setSupportUnread(update.unread)
    updateListeners.forEach((listener) => listener(update))
  })
  connection.start().catch(() => { /* compteur à jour au prochain écran */ })
}

function retain(): () => void {
  users += 1
  if (users === 1) {
    refreshSupportUnread()
    connect()
  }
  return () => {
    users -= 1
    if (users === 0 && connection) {
      void connection.stop().catch(() => {})
      connection = null
    }
  }
}

/** Nombre de réponses non lues ; enabled = false (administration, compte sans espace usager) : 0, sans requête. */
export function useSupportUnread(enabled: boolean): number {
  useEffect(() => (enabled ? retain() : undefined), [enabled])
  const value = useSyncExternalStore(
    (listener) => { listeners.add(listener); return () => { listeners.delete(listener) } },
    () => unread,
  )
  return enabled ? value : 0
}

/** Réagit aux avis d'une demande (nouvelle réponse du support sur le fil ouvert). */
export function useSupportUpdates(onUpdate: (update: SupportUpdate) => void): void {
  const handler = useRef(onUpdate)
  useEffect(() => { handler.current = onUpdate }, [onUpdate])
  useEffect(() => {
    const listener = (update: SupportUpdate) => handler.current(update)
    updateListeners.add(listener)
    const release = retain()
    return () => {
      updateListeners.delete(listener)
      release()
    }
  }, [])
}
