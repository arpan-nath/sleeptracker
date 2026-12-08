// src/shell/supportQueue.ts — assistance (#109), côté support : nombre de demandes qui attendent une réponse, affiché
// dans le menu d'administration, et avis en temps réel (hub /hubs/support, « SupportQueueUpdated »). Une seule requête
// et une seule connexion pour toute l'app, ouvertes tant qu'un composant les utilise. Sans SignalR, le compteur est
// relu à chaque ouverture d'un écran du support.
import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr'
import { useEffect, useRef, useSyncExternalStore } from 'react'
import { getAccessToken } from '../api/apiFetch'
import { getSupportOpenCount } from '../api/support'

/**
 * reason : « created » (nouvelle demande), « reply » (l'utilisateur a répondu), « answered » (un membre du support a
 * répondu) ou « resolved ».
 */
export interface SupportQueueUpdate { requestId: number; open: number; reason: 'created' | 'reply' | 'answered' | 'resolved' }

const reasons: readonly string[] = ['created', 'reply', 'answered', 'resolved']
let open = 0
// Avis SignalR reçus : une relecture HTTP partie avant le dernier avis ne remet pas une valeur périmée
let updates = 0
const listeners = new Set<() => void>()
const updateListeners = new Set<(update: SupportQueueUpdate) => void>()
let users = 0
let connection: HubConnection | null = null

function setOpen(value: number): void {
  if (!Number.isInteger(value) || value < 0 || value === open) return
  open = value
  listeners.forEach((listener) => listener())
}

/** Relit le compteur (après une réponse ou une résolution, par exemple). */
export function refreshSupportOpen(): void {
  const startedAt = updates
  getSupportOpenCount()
    .then((result) => { if (updates === startedAt) setOpen(result.open) })
    .catch(() => { /* compteur inchangé */ })
}

function connect(): void {
  connection = new HubConnectionBuilder()
    .withUrl('/hubs/support', { accessTokenFactory: async () => (await getAccessToken()) ?? '' })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build()
  connection.on('SupportQueueUpdated', (update: SupportQueueUpdate) => {
    if (!Number.isInteger(update?.requestId) || !Number.isInteger(update?.open) || !reasons.includes(update?.reason)) return
    updates += 1
    setOpen(update.open)
    updateListeners.forEach((listener) => listener(update))
  })
  connection.start().catch(() => { /* compteur à jour au prochain écran */ })
}

function retain(): () => void {
  users += 1
  if (users === 1) {
    refreshSupportOpen()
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

/** Demandes qui attendent le support ; enabled = false (compte sans rôle du support) : 0, sans requête. */
export function useSupportOpen(enabled: boolean): number {
  useEffect(() => (enabled ? retain() : undefined), [enabled])
  const value = useSyncExternalStore(
    (listener) => { listeners.add(listener); return () => { listeners.delete(listener) } },
    () => open,
  )
  return enabled ? value : 0
}

/** Réagit aux avis de la file (nouvelle demande, réponse de l'utilisateur ou d'un autre membre, résolution). */
export function useSupportQueueUpdates(onUpdate: (update: SupportQueueUpdate) => void): void {
  const handler = useRef(onUpdate)
  useEffect(() => { handler.current = onUpdate }, [onUpdate])
  useEffect(() => {
    const listener = (update: SupportQueueUpdate) => handler.current(update)
    updateListeners.add(listener)
    const release = retain()
    return () => {
      updateListeners.delete(listener)
      release()
    }
  }, [])
}
