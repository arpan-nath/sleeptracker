// src/api/habitEntries.ts — /api/habit-entries : journées d'habitudes de l'utilisateur connecté (liste, création,
// modification, suppression). Contrats de backend-dotnet/…/DTOs/Habits (HabitEntryDto, HabitEntryRequest).
// Le score d'habitudes est calculé par le serveur : le client n'en calcule aucun.
import { apiFetch } from './apiFetch'

/** Bornes de saisie, identiques à EntryLimits (Services/Validation) ; le serveur revalide tout. */
export const habitLimits = {
  maxAlcoholDrinks: 20,
  maxScreenMinutes: 600,
  maxExerciseMinutes: 600,
  maxNapMinutes: 300,
  maxNotesLength: 1000,
} as const

export interface HabitEntry {
  id: number
  recordedTimeZoneId?: string
  displayCaffeineLastTime?: string | null
  /** « 2026-11-26 » */
  date: string
  /** Heure de la dernière caféine, « 15:30:00 » ; null = pas de caféine ce jour-là. */
  caffeineLastTime: string | null
  alcoholDrinks: number
  screenMinutesBeforeBed: number
  exerciseMinutes: number
  stressLevel: number
  napMinutes: number
  notes: string | null
  /** Score d'habitudes de la même date (0-100, informatif) ; null tant qu'il n'est pas calculé. */
  habitScore: number | null
}

/** Corps de POST et PUT ; l'identifiant passe par l'URL, jamais dans le corps. */
export interface HabitEntryRequest {
  date: string
  caffeineLastTime: string | null
  alcoholDrinks: number
  screenMinutesBeforeBed: number
  exerciseMinutes: number
  stressLevel: number
  napMinutes: number
  notes: string | null
}

const base = '/api/habit-entries'

/** Journées de la plus récente à la plus ancienne. */
export function getHabitEntries(signal?: AbortSignal): Promise<HabitEntry[]> {
  return apiFetch<HabitEntry[]>(base, { signal })
}

export function createHabitEntry(request: HabitEntryRequest): Promise<HabitEntry> {
  return apiFetch<HabitEntry>(base, { method: 'POST', body: JSON.stringify(request) })
}

export function updateHabitEntry(id: number, request: HabitEntryRequest): Promise<HabitEntry> {
  return apiFetch<HabitEntry>(`${base}/${id}`, { method: 'PUT', body: JSON.stringify(request) })
}

export function deleteHabitEntry(id: number): Promise<void> {
  return apiFetch<void>(`${base}/${id}`, { method: 'DELETE' })
}
