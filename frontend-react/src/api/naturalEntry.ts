// src/api/naturalEntry.ts — /api/natural-entry : saisie en langage naturel (#58). Contrats de
// backend-dotnet/…/DTOs/Sleep/NaturalEntryDto.cs. N'enregistre rien : la proposition préremplit le formulaire, que
// l'utilisateur vérifie puis enregistre par POST /api/sleep-entries.
import { apiFetch } from './apiFetch'

export interface NaturalEntryStatus {
  /** Faux sans fournisseur d'IA : la zone de saisie n'est pas affichée. */
  available: boolean
  maxLength: number
}

/** Proposition vérifiée par le serveur ; null = valeur non comprise, champ laissé vide. */
export interface NaturalEntryDraft {
  /** Date du réveil, « 2026-12-01 ». */
  date: string | null
  /** « 23:30:00 » */
  bedtime: string | null
  wakeTime: string | null
  sleepOnsetMinutes: number | null
  awakenings: number | null
  qualityRating: number | null
  refreshmentRating: number | null
  /** Proposition de démonstration, sans IA (développement et tests). */
  isDemo: boolean
}

const base = '/api/natural-entry'

export function getNaturalEntryStatus(signal?: AbortSignal): Promise<NaturalEntryStatus> {
  return apiFetch<NaturalEntryStatus>(base, { signal })
}

/** 422 (codes « empty », « too_long », « nothing_found »), 429 (trop de demandes) ou 503 (analyse impossible). */
export function parseNaturalEntry(sentence: string): Promise<NaturalEntryDraft> {
  return apiFetch<NaturalEntryDraft>(base, { method: 'POST', body: JSON.stringify({ sentence }) })
}
