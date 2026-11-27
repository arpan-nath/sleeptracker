// src/api/dashboard.ts — GET /api/dashboard : contrat de DashboardDto (backend-dotnet/…/DTOs/Dashboard/DashboardDto.cs).
// Tout est déjà calculé par le serveur : le client n'additionne ni ne moyenne rien.
import { apiFetch } from './apiFetch'

/** Périodes acceptées par le serveur (DashboardPeriods) ; toute autre valeur devient 7. */
export const periods = [7, 30, 90] as const
export const defaultPeriod = 7

export interface LatestScore {
  date: string
  totalScore: number
  durationScore: number
  qualityScore: number
  routineScore: number
  subjectivePoints: number | null
  efficiencyPoints: number | null
  refreshmentPoints: number | null
}

export interface PeriodSummary {
  nights: number
  averageSleepMinutes: number | null
  /** Durée moyenne − objectif (négatif = sous l'objectif). */
  averageGapMinutes: number | null
  averageQuality: number | null
  averageScore: number | null
  /** Heures « en minutes depuis 18 h » (DayStartHour), pour que 23 h et 1 h restent proches. */
  bedtimeMeanMinutes: number | null
  wakeTimeMeanMinutes: number | null
  bedtimeStdDevMinutes: number | null
  wakeTimeStdDevMinutes: number | null
}

export interface DashboardNight {
  id: number
  date: string
  /** « 23:00:00 » */
  bedtime: string
  wakeTime: string
  bedtimeMinutes: number
  wakeTimeMinutes: number
  actualSleepMinutes: number
  qualityRating: number
  totalScore: number | null
}

export interface Dashboard {
  period: number
  today: string
  totalNights: number
  lastNightDate: string | null
  latestScore: LatestScore | null
  latestHabitScore: { date: string; habitScore: number } | null
  summary: PeriodSummary
  /** Nuits de la période, de la plus ancienne à la plus récente. */
  nights: DashboardNight[]
  /** Cinq nuits les plus récentes, toutes périodes confondues. */
  recentNights: DashboardNight[]
  targetSleepHours: number
  targetSleepMinutes: number
  goal: string | null
  creditBalance: number
  routineWindowDays: number
  dayStartHour: number
}

export function getDashboard(period: number, signal?: AbortSignal): Promise<Dashboard> {
  return apiFetch<Dashboard>(`/api/dashboard?period=${encodeURIComponent(period)}`, { signal })
}
