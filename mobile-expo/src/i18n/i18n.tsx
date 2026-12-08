// src/i18n/i18n.tsx — langue de l'app : celle du téléphone si elle est proposée (FR, EN, ES), sinon le français.
import { getLocales } from 'expo-localization'
import { createContext, useContext, useMemo, type ReactNode } from 'react'
import { languages, messages, type Language, type MessageKey } from './messages'

export function deviceLanguage(): Language {
  for (const locale of getLocales()) {
    const code = locale.languageCode?.toLowerCase()
    if (code && (languages as readonly string[]).includes(code)) return code as Language
  }
  return 'fr'
}

/** Langue courante, lue par apiFetch pour l'en-tête Accept-Language (messages d'erreur traduits par l'API). */
export let currentLanguage: Language = deviceLanguage()

interface I18n {
  lang: Language
  t: (key: MessageKey, values?: Record<string, string | number>) => string
  /** « 8 décembre 2026 » */
  formatDate: (iso: string) => string
  /** « 8 déc., 14 h 05 » */
  formatDateTime: (iso: string) => string
}

const I18nContext = createContext<I18n | null>(null)

export function I18nProvider({ children }: { children: ReactNode }) {
  const lang = currentLanguage
  const value = useMemo<I18n>(() => {
    const dict = messages[lang]
    const date = new Intl.DateTimeFormat(lang, { day: 'numeric', month: 'long', year: 'numeric' })
    const dateTime = new Intl.DateTimeFormat(lang, { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' })
    return {
      lang,
      t: (key, values) => dict[key].replace(/\{(\w+)\}/g, (_, name: string) => String(values?.[name] ?? '')),
      // Dates « DateOnly » (AAAA-MM-JJ) lues comme jours civils, sans décalage de fuseau
      formatDate: (iso) => date.format(/^\d{4}-\d{2}-\d{2}$/.test(iso) ? new Date(`${iso}T12:00:00`) : new Date(utc(iso))),
      formatDateTime: (iso) => dateTime.format(new Date(utc(iso))),
    }
  }, [lang])
  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>
}

/** Les dates UTC de l'API arrivent sans « Z » (DateTime .NET) : on le rajoute pour ne pas les lire en heure locale. */
function utc(iso: string): string {
  return /[zZ]|[+-]\d{2}:\d{2}$/.test(iso) ? iso : `${iso}Z`
}

export function useI18n(): I18n {
  const value = useContext(I18nContext)
  if (!value) throw new Error('useI18n doit être appelé sous I18nProvider.')
  return value
}
