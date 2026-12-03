// src/api/habitLinks.ts — /api/habit-links : liens habitudes → score (évolution #55). Contrats de
// backend-dotnet/…/DTOs/Habits/HabitLinksDto.cs et Controllers/Api/HabitLinksApiController.cs.
// Tout est calculé par le serveur (moyennes, écarts, seuils) : le client n'en calcule aucun.
import type { Language } from '../i18n/messages'
import { apiFetch } from './apiFetch'

export type HabitLinkKey = 'late-caffeine' | 'alcohol' | 'screens' | 'exercise' | 'high-stress' | 'long-nap'
export type HabitLinkStatus = 'higher' | 'lower' | 'similar' | 'insufficient'

export interface HabitLink {
  key: HabitLinkKey
  /** « 14:00 » pour la caféine, sinon un nombre (minutes, verres, niveau) en texte. */
  threshold: string
  nightsWith: number
  nightsWithout: number
  /** Moyennes sur 100 et écart (avec − sans) ; null quand status vaut « insufficient ». */
  averageWith: number | null
  averageWithout: number | null
  difference: number | null
  status: HabitLinkStatus
}

export interface HabitLinks {
  start: string
  end: string
  windowDays: number
  pairedNights: number
  minimumNightsPerSide: number
  similarThreshold: number
  /** Habitudes comparables d'abord (plus grand écart en premier), puis les autres. */
  habits: HabitLink[]
}

export interface HabitLinksResponse {
  links: HabitLinks
  /** Formulation sans IA, dans la langue de la requête ; null sans habitude comparable. */
  text: string | null
  /** La formulation par l'IA (ou la démonstration) peut être demandée. */
  canFormulate: boolean
}

export interface HabitLinksNarrative {
  text: string
  source: 'ai' | 'demo' | 'fallback'
}

/** lang : langue affichée par le client ; le texte du serveur la suit, même si le cookie de l'app Razor en dit une autre. */
export function getHabitLinks(lang: Language): Promise<HabitLinksResponse> {
  return apiFetch<HabitLinksResponse>(`/api/habit-links?lang=${lang}`)
}

/** Formulation par l'IA ; undefined (204) sans habitude comparable. */
export function getHabitLinksNarrative(lang: Language): Promise<HabitLinksNarrative | undefined> {
  return apiFetch<HabitLinksNarrative | undefined>(`/api/habit-links/narrative?lang=${lang}`)
}
