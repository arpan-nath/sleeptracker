// src/api/experiments.ts — /api/experiments : expériences personnelles (évolution #56). Contrat de
// backend-dotnet/…/DTOs/Experiments/ExperimentsDto.cs. Moyennes, écart et nuits sont calculés par le serveur.
import { apiFetch } from './apiFetch'
import type { MessageKey } from '../i18n/messages'

export type ExperimentStatus = 'InProgress' | 'Completed' | 'Stopped'

/** Textes des expériences, mêmes clés que ExperimentCatalog (Services/Experiments) côté serveur. */
export const experimentTexts: Record<string, { title: MessageKey; description: MessageKey }> = {
  'no-screens': { title: '7 evenings without screens', description: 'No screen time before bed for 7 nights.' },
  'no-late-caffeine': {
    title: 'No caffeine after 2 p.m.',
    description: 'Your last coffee, tea or energy drink at 2 p.m. at the latest, for 7 days.',
  },
  'no-alcohol': { title: '7 days without alcohol', description: 'No alcoholic drink for 7 days.' },
  'daily-exercise': {
    title: '30 minutes of activity a day',
    description: 'At least 30 minutes of physical activity each day, for 7 days.',
  },
}

/** Moyenne des scores des nuits notées de from à to (incluses) ; période vide si to précède from. */
export interface ScoreAverage {
  from: string
  to: string
  nights: number
  averageScore: number | null
}

export interface CurrentExperiment {
  key: string
  status: ExperimentStatus
  startDate: string
  stoppedOn: string | null
  durationNights: number
  /** Nuits de l'expérience déjà arrivées (0 le jour du lancement). */
  nightsElapsed: number
  firstNight: string
  lastNight: string
  before: ScoreAverage
  during: ScoreAverage
  /** during − before en points ; null s'il manque des nuits d'un côté. */
  difference: number | null
  habitDays: number
  habitDaysFollowed: number
}

export interface Experiments {
  catalog: Array<{ key: string; durationNights: number }>
  /** En cours, ou la dernière terminée ou arrêtée ; null si aucune n'a été commencée. */
  current: CurrentExperiment | null
  minimumNights: number
  referenceDays: number
}

const base = '/api/experiments'

export function getExperiments(signal?: AbortSignal): Promise<Experiments> {
  return apiFetch<Experiments>(base, { signal })
}

/** 409 si une expérience est déjà en cours ; 422 si la clé est inconnue. */
export function startExperiment(key: string): Promise<Experiments> {
  return apiFetch<Experiments>(base, { method: 'POST', body: JSON.stringify({ key }) })
}

/** Arrête l'expérience affichée ; 404 s'il n'y en a pas ou si elle a été remplacée entre-temps (autre onglet). */
export function stopExperiment(key: string, startDate: string): Promise<Experiments> {
  return apiFetch<Experiments>(`${base}/current/stop`, { method: 'POST', body: JSON.stringify({ key, startDate }) })
}
