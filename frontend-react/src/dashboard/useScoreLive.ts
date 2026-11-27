// src/dashboard/useScoreLive.ts — écoute le hub SignalR /hubs/score (message « ScoreUpdated », envoyé à l'utilisateur
// connecté seulement) et prévient le tableau de bord, qui recharge alors ses chiffres auprès du serveur.
// Optionnel comme dans l'app Razor : si le hub est injoignable, la page garde les chiffres chargés.
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useEffect, useRef } from 'react'
import { getAccessToken } from '../api/apiFetch'

/** Score d'une nuit après recalcul (ScoreUpdatedMessage) ; tous les scores à null quand la nuit est supprimée. */
export interface ScoreUpdatedMessage {
  date: string
  totalScore: number | null
  durationScore: number | null
  qualityScore: number | null
  routineScore: number | null
  habitScore: number | null
  calculatedAt: string
}

const hubPath = '/hubs/score'

export function useScoreLive(onUpdated: (scores: ScoreUpdatedMessage[]) => void): void {
  // Dernière fonction reçue, sans recréer la connexion à chaque rendu
  const handler = useRef(onUpdated)
  useEffect(() => {
    handler.current = onUpdated
  }, [onUpdated])

  useEffect(() => {
    const connection = new HubConnectionBuilder()
      // Jeton JWT quand l'issue #45 le fournira ; sinon le cookie de session suffit
      .withUrl(hubPath, { accessTokenFactory: async () => (await getAccessToken()) ?? '' })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    connection.on('ScoreUpdated', (scores: ScoreUpdatedMessage[]) => {
      if (Array.isArray(scores) && scores.length > 0) handler.current(scores)
    })

    // Démarrage au tour suivant : un montage aussitôt démonté (StrictMode en développement) n'ouvre aucune connexion
    const timer = window.setTimeout(() => {
      connection.start().catch(() => {
        /* hub injoignable ou connexion refusée : la page garde ses chiffres */
      })
    }, 0)

    return () => {
      window.clearTimeout(timer)
      void connection.stop().catch(() => {})
    }
  }, [])
}
