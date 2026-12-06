// src/api/adminSummary.ts — synthèse IA de l'administration (issue #86) : Controllers/Api/Admin/AdminSummaryApiController.cs.
// Même service, cache de 30 minutes, limite par compte et PDF que l'interface Razor.
import { apiBlobFetch, apiFetch } from './apiFetch'
import type { Language } from '../i18n/messages'
import { comparisonModes, statisticsPeriods, type ComparisonMode, type StatisticsPeriod } from './admin'

/** Période envoyée à l'IA : celle des statistiques affichées, sinon les 30 derniers jours (dates UTC « yyyy-MM-dd »). */
export interface SummarySelection {
  from: string
  to: string
  period: StatisticsPeriod
  comparisonMode: ComparisonMode
  referenceFrom: string
  referenceTo: string
}

export interface SummaryResult {
  data: {
    from: string
    to: string
    previousFrom: string
    previousTo: string
    /** StatisticsComparisonMode : 0 sans comparaison */
    comparisonMode: number
    metrics: Array<{ label: string; currentComplete: boolean; previousComplete: boolean }>
    sections: Array<{ key: string; currentState: Array<{ label: string; value: number }> }> | null
    today: { date: string; items: Array<{ key: string; count: number; oldestPendingDays: number | null }> } | null
  }
  report: {
    overview: string
    sections: Array<{ key: string; assessment: string; attention: string }>
    limitations: string
    todaySummary: string | null
  }
  generatedAt: string
  period: number
}

const endpoint = '/api/admin/summary'

const query = (selection: SummarySelection) => new URLSearchParams(Object.entries(selection).filter(([, v]) => v) as Array<[string, string]>)

/** Dernier rapport conservé pour cette sélection (undefined : aucun, réponse 204). */
export const getLatestSummary = (selection: SummarySelection, lang: Language) => apiFetch<SummaryResult | undefined>(`${endpoint}?${query(selection)}`, { headers: { 'Accept-Language': lang } })

export const generateSummary = (selection: SummarySelection, lang: Language) => apiFetch<SummaryResult>(endpoint, {
  method: 'POST',
  headers: { 'Accept-Language': lang },
  // Corps JSON : énumérations C# en valeurs numériques (la requête GET accepte les noms, pas le corps JSON)
  body: JSON.stringify({
    ...selection,
    period: statisticsPeriods.indexOf(selection.period),
    comparisonMode: comparisonModes.indexOf(selection.comparisonMode),
    referenceFrom: selection.referenceFrom || null,
    referenceTo: selection.referenceTo || null,
  }),
})

/** PDF du rapport ; download : téléchargement compté dans l'audit, comme dans Razor. 410 : rapport expiré ou remplacé. */
export const getSummaryPdf = (generatedAt: string, lang: Language, download = false) =>
  apiBlobFetch(`${endpoint}/pdf?${new URLSearchParams({ generatedAt, ...(download ? { download: 'true' } : {}) })}`, { headers: { 'Accept-Language': lang } })
