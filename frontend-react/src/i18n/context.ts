// src/i18n/context.ts — contexte de langue du client React (fourni par I18nProvider) et son hook.
import { createContext, useContext } from 'react'
import type { Language, MessageKey } from './messages'

export interface I18n {
  lang: Language
  setLang: (lang: Language) => void
  t: (key: MessageKey, ...args: Array<string | number>) => string
  /** « 7 h 25 » ; sous une heure, « 45 min » (valeur absolue, comme DurationText). */
  duration: (minutes: number) => string
  /** « 1 nuit », « 14 nuits ». */
  nights: (count: number) => string
  /** Nombre à une décimale au plus, « — » si absent. */
  number: (value: number | null | undefined) => string
  /** « mercredi 26 novembre ». */
  dayLong: (iso: string) => string
  /** « mer. 26 nov. ». */
  dayShort: (iso: string) => string
  /** « 23:00 » depuis « 23:00:00 ». */
  clock: (time: string) => string
}

export const I18nContext = createContext<I18n | null>(null)

export function useI18n(): I18n {
  const context = useContext(I18nContext)
  if (!context) throw new Error('useI18n doit être utilisé sous <I18nProvider>.')
  return context
}
