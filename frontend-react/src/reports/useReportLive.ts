import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useEffect, useRef } from 'react'
import { getAccessToken } from '../api/apiFetch'

interface ReportUpdate {
  reportId: number
  status: 'ready' | 'failed'
}

export function useReportLive(enabled: boolean, onUpdated: (update: ReportUpdate) => void): void {
  const handler = useRef(onUpdated)
  useEffect(() => { handler.current = onUpdated }, [onUpdated])

  useEffect(() => {
    if (!enabled) return
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/score', { accessTokenFactory: async () => (await getAccessToken()) ?? '' })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()
    connection.on('ReportUpdated', (update: ReportUpdate) => {
      if (Number.isInteger(update?.reportId) && (update.status === 'ready' || update.status === 'failed')) {
        handler.current(update)
      }
    })
    const timer = window.setTimeout(() => {
      connection.start().catch(() => { /* les rapports restent accessibles avec la vérification périodique */ })
    }, 0)
    return () => {
      window.clearTimeout(timer)
      void connection.stop().catch(() => {})
    }
  }, [enabled])
}
