// src/realtime/SupportLiveProvider.tsx — une seule connexion au hub pour toute l'app : compteur de non-lus,
// dernière mise à jour reçue (les écrans relisent l'API) et relecture au retour au premier plan.
import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { AppState } from 'react-native'
import { supportApi } from '../api/support'
import { useSupportLive, type TicketUpdate } from './useSupportLive'

interface Live {
  unread: number
  /** Change à chaque notification ou retour au premier plan : dépendance des écrans qui relisent l'API. */
  revision: number
  lastUpdate: TicketUpdate | null
  refreshUnread: () => void
}

const LiveContext = createContext<Live | null>(null)

export function SupportLiveProvider({ enabled, children }: { enabled: boolean; children: ReactNode }) {
  const [unread, setUnread] = useState(0)
  const [revision, setRevision] = useState(0)
  const [lastUpdate, setLastUpdate] = useState<TicketUpdate | null>(null)

  const refreshUnread = useCallback(() => {
    if (!enabled) return
    supportApi.unread().then((r) => setUnread(r.count)).catch(() => {})
  }, [enabled])

  useEffect(() => { refreshUnread() }, [refreshUnread])

  useSupportLive(enabled, useCallback((update: TicketUpdate) => {
    setLastUpdate(update)
    setRevision((n) => n + 1)
    refreshUnread()
  }, [refreshUnread]))

  useEffect(() => {
    const sub = AppState.addEventListener('change', (state) => {
      if (state === 'active') { setRevision((n) => n + 1); refreshUnread() }
    })
    return () => sub.remove()
  }, [refreshUnread])

  const value = useMemo(() => ({ unread, revision, lastUpdate, refreshUnread }), [unread, revision, lastUpdate, refreshUnread])
  return <LiveContext.Provider value={value}>{children}</LiveContext.Provider>
}

export function useLive(): Live {
  const value = useContext(LiveContext)
  if (!value) throw new Error('useLive doit être appelé sous SupportLiveProvider.')
  return value
}
