import { apiBlobFetch, apiFetch } from './apiFetch'
import type { Language } from '../i18n/messages'

export interface ReportNight {
  date: string
  bedtime: string
  wakeTime: string
  sleepMinutes: number
  qualityRating: number
  score: number | null
  displayBedtimeDate: string | null
  displayWakeDate: string | null
  previousHabitScore: number | null
}

export interface HabitLink {
  key: string
  threshold: string
  nightsWith: number
  nightsWithout: number
  averageWith: number | null
  averageWithout: number | null
  difference: number | null
  status: 'higher' | 'lower' | 'similar' | 'insufficient'
}

export interface HabitLinks {
  start: string
  end: string
  windowDays: number
  pairedNights: number
  minimumNightsPerSide: number
  similarThreshold: number
  habits: HabitLink[]
}

export interface ReportScores {
  version: number
  start: string
  end: string
  nights: number
  scoredNights: number
  averageScore: number | null
  averageDurationScore: number | null
  averageQualityScore: number | null
  averageRoutineScore: number | null
  averageSubjectivePoints: number | null
  averageEfficiencyPoints: number | null
  averageRefreshmentPoints: number | null
  averageSleepMinutes: number
  targetSleepMinutes: number
  averageGapMinutes: number
  averageQuality: number
  bedtimeStdDevMinutes: number
  wakeTimeStdDevMinutes: number
  nightList: ReportNight[]
  habitLinks: HabitLinks | null
  habitScore: { scoredDays: number; averageScore: number | null } | null
}

export interface ReportDetail {
  id: number
  createdAt: string
  scores: ReportScores
  recommendations: {
    source: string
    summary: string
    items: Array<{ title: string; text: string }>
    /** Vrai quand le texte de l'IA n'existe pas dans la langue demandée : résumé rédigé par SleepTrack depuis les scores. */
    summaryFromScores?: boolean
  }
}

export interface ReportsPage {
  creditBalance: number
  availableCredits: number
  today: string
  lastNightDate: string | null
  generationAvailable: boolean
  emailAvailable: boolean
  maskedEmail: string | null
  weeklySummarySubscribed: boolean
  reports: Array<{
    id: number
    start: string
    end: string
    createdAt: string
    isPending: boolean
    nights: number | null
    averageScore: number | null
  }>
  selected: ReportDetail | null
}

export interface ReportsPageResponse {
  page: ReportsPage
  dateRangeStart: string
  dateRangeEnd: string
  pendingRequestId: number | null
  status: 'request-failed' | 'emailed' | 'email-unavailable' | null
  weeklySummaryStatus: 'enabled' | 'disabled' | 'unavailable' | null
  weeklySummaryAvailable: boolean
  maxRangeDays: number
}

// Langue passée explicitement (issue #104) : résumé, recommandations, PDF et courriel suivent la langue affichée,
// même si <html lang> n'est pas encore à jour au moment de l'appel (effet du parent I18nProvider exécuté après).
const languageHeaders = (lang: Language) => ({ 'Accept-Language': lang })

export function getReports(search: string, lang: Language): Promise<ReportsPageResponse> {
  return apiFetch<ReportsPageResponse>(`/api/reports${search}`, { headers: languageHeaders(lang) })
}

export function createReport(dateRangeStart: string, dateRangeEnd: string, lang: Language): Promise<{ id: number }> {
  return apiFetch<{ id: number }>('/api/reports', {
    method: 'POST',
    headers: languageHeaders(lang),
    body: JSON.stringify({ dateRangeStart, dateRangeEnd }),
  })
}

export function sendReportEmail(id: number, lang: Language): Promise<{ status: 'emailed' | 'email-unavailable' }> {
  return apiFetch<{ status: 'emailed' | 'email-unavailable' }>(`/api/reports/${id}/email`, { method: 'POST', headers: languageHeaders(lang) })
}

export function setWeeklySummary(enabled: boolean): Promise<{ status: string; subscribed: boolean }> {
  return apiFetch<{ status: string; subscribed: boolean }>('/api/reports/weekly-summary', {
    method: 'POST',
    body: JSON.stringify({ enabled }),
  })
}

export function getReportStatus(id: number): Promise<{ ready: boolean }> {
  return apiFetch<{ ready: boolean }>(`/api/reports/${id}/status`, { cache: 'no-store' })
}

export function getReportPdf(id: number, lang: Language): Promise<Blob> {
  return apiBlobFetch(`/api/reports/${id}/pdf`, { headers: languageHeaders(lang) })
}
