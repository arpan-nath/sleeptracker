// src/i18n/I18nProvider.tsx — langue du client React (FR par défaut, EN, ES) et mises en forme localisées.
// La langue choisie est gardée dans localStorage (« st-lang ») ; sinon celle du navigateur, sinon le français.
// Les formats suivent ceux de l'app Razor : « 7 h 25 », « 45 min », « mercredi 26 novembre ».
import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { I18nContext, type I18n } from './context'
import { asDate, format } from './format'
import { languages, messages, type Language, type MessageKey } from './messages'

const STORAGE_KEY = 'st-lang'

function isLanguage(value: string | null | undefined): value is Language {
  return !!value && (languages as readonly string[]).includes(value)
}

/** « samedi 21 novembre » (long) ou « sam. 21 nov. » (short) : jour de la semaine, jour, mois, séparés par des espaces. */
function dateParts(lang: Language, width: 'long' | 'short'): (date: Date) => string {
  const formatter = new Intl.DateTimeFormat(lang, { weekday: width, day: 'numeric', month: width })
  return (date) => {
    const parts = formatter.formatToParts(date)
    const part = (type: Intl.DateTimeFormatPartTypes) => parts.find((p) => p.type === type)?.value ?? ''
    return `${part('weekday')} ${part('day')} ${part('month')}`
  }
}

function detectLanguage(): Language {
  try {
    const stored = localStorage.getItem(STORAGE_KEY)
    if (isLanguage(stored)) return stored
  } catch {
    /* stockage indisponible (navigation privée) : langue du navigateur */
  }
  const browser = navigator.language?.slice(0, 2).toLowerCase()
  return isLanguage(browser) ? browser : 'fr'
}

export function I18nProvider({ children }: { children: ReactNode }) {
  const [lang, setLangState] = useState<Language>(detectLanguage)

  useEffect(() => {
    document.documentElement.lang = lang
  }, [lang])

  const setLang = useCallback((next: Language) => {
    setLangState(next)
    try {
      localStorage.setItem(STORAGE_KEY, next)
    } catch {
      /* choix gardé pour la session seulement */
    }
  }, [])

  const value = useMemo<I18n>(() => {
    const dict = messages[lang]
    const t = (key: MessageKey, ...args: Array<string | number>) => format(dict[key], ...args)
    const numberFormat = new Intl.NumberFormat(lang, { maximumFractionDigits: 1 })
    // Ordre « jour de la semaine, jour, mois » dans toutes les langues, comme les formats .NET de la vue Razor
    // (« dddd d MMMM » : « samedi 21 novembre », « Saturday 21 November », « sábado 21 noviembre »)
    const longDate = dateParts(lang, 'long')
    const shortDate = dateParts(lang, 'short')
    return {
      lang,
      setLang,
      t,
      duration: (minutes) => {
        const m = Math.abs(minutes)
        return m < 60 ? t('{0} min', m) : t('{0} h {1:00}', Math.floor(m / 60), m % 60)
      },
      nights: (count) => (count === 1 ? t('{0} night', count) : t('{0} nights', count)),
      number: (n) => (n === null || n === undefined ? '—' : numberFormat.format(n)),
      dayLong: (iso) => longDate(asDate(iso)),
      dayShort: (iso) => shortDate(asDate(iso)),
      clock: (time) => time.slice(0, 5),
    }
  }, [lang, setLang])

  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>
}
