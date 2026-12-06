// src/admin/summarySelection.ts — période des statistiques affichées, partagée avec le rapport IA de la colonne latérale
// (comme data-st-ai-selection dans Views/Admin/_Statistics.cshtml). null : aucune statistique affichée, le rapport
// prend alors les 30 derniers jours (comme _AdminAiReport.cshtml hors de l'accueil).
import { useSyncExternalStore } from 'react'
import type { SummarySelection } from '../api/adminSummary'

let current: SummarySelection | null = null
const listeners = new Set<() => void>()

export function setSummarySelection(selection: SummarySelection | null): void {
  if (JSON.stringify(selection) === JSON.stringify(current)) return
  current = selection
  listeners.forEach((listener) => listener())
}

export function useSummarySelection(): SummarySelection | null {
  return useSyncExternalStore((listener) => { listeners.add(listener); return () => { listeners.delete(listener) } }, () => current)
}
