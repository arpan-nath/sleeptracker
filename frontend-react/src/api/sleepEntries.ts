// src/api/sleepEntries.ts — /api/sleep-entries : nuits de l'utilisateur connecté (liste, création, modification,
// suppression) et aperçu de la durée. Contrats de backend-dotnet/…/DTOs/Sleep (SleepEntryDto, SleepEntryRequest,
// SleepDurationDto). Durées et scores sont calculés par le serveur : le client n'en calcule aucun.
import { apiFetch } from './apiFetch'

/** Bornes de saisie, identiques à EntryLimits (Services/Validation) ; le serveur revalide tout. */
export const sleepLimits = {
  maxSleepOnsetMinutes: 300,
  maxAwakenings: 20,
  maxNotesLength: 1000,
} as const

export interface SleepEntry {
  id: number
  /** Date du réveil, « 2026-11-26 ». */
  date: string
  /** « 23:00:00 » */
  bedtime: string
  wakeTime: string
  sleepOnsetMinutes: number
  awakenings: number
  qualityRating: number
  refreshmentRating: number
  notes: string | null
  actualSleepMinutes: number
  /** Score total de la nuit (0-100) ; null tant qu'il n'est pas calculé. */
  totalScore: number | null
}

/** Corps de POST et PUT ; l'identifiant passe par l'URL, jamais dans le corps. */
export interface SleepEntryRequest {
  date: string
  bedtime: string
  wakeTime: string
  /** null quand le champ est vide (le formulaire le signale avant tout envoi). */
  sleepOnsetMinutes: number | null
  awakenings: number | null
  qualityRating: number | null
  refreshmentRating: number | null
  notes: string | null
}

export interface SleepDuration {
  timeInBedMinutes: number
  sleepOnsetMinutes: number
  awakenings: number
  minutesPerAwakening: number
  /** 0 ou moins quand les valeurs ne laissent aucun temps de sommeil. */
  actualSleepMinutes: number
  targetMinutes: number
  /** Durée réelle − objectif (négatif = sous l'objectif). */
  gapMinutes: number
}

const base = '/api/sleep-entries'

/** Nuits de la plus récente à la plus ancienne. */
export function getSleepEntries(signal?: AbortSignal): Promise<SleepEntry[]> {
  return apiFetch<SleepEntry[]>(base, { signal })
}

export function createSleepEntry(request: SleepEntryRequest): Promise<SleepEntry> {
  return apiFetch<SleepEntry>(base, { method: 'POST', body: JSON.stringify(request) })
}

/**
 * Saisie express (« comme hier », #52) : enregistre la nuit de `date` avec les valeurs de la veille, sans les notes.
 * 404 sans nuit la veille, 409 si la date est déjà saisie, 422 si elle est refusée (date future).
 */
export function createSleepEntryLikeYesterday(date: string): Promise<SleepEntry> {
  return apiFetch<SleepEntry>(`${base}/like-yesterday`, { method: 'POST', body: JSON.stringify({ date }) })
}

export function updateSleepEntry(id: number, request: SleepEntryRequest): Promise<SleepEntry> {
  return apiFetch<SleepEntry>(`${base}/${id}`, { method: 'PUT', body: JSON.stringify(request) })
}

export function deleteSleepEntry(id: number): Promise<void> {
  return apiFetch<void>(`${base}/${id}`, { method: 'DELETE' })
}

/** Aperçu de la durée réelle et de l'écart à l'objectif, sans rien enregistrer. Heures « 23:00 » ou « 23:00:00 ». */
export function getSleepDuration(
  query: { bedtime: string; wakeTime: string; sleepOnsetMinutes: number; awakenings: number },
  signal?: AbortSignal,
): Promise<SleepDuration> {
  const params = new URLSearchParams({
    bedtime: query.bedtime,
    wakeTime: query.wakeTime,
    sleepOnsetMinutes: String(query.sleepOnsetMinutes),
    awakenings: String(query.awakenings),
  })
  return apiFetch<SleepDuration>(`${base}/duration?${params}`, { signal })
}
