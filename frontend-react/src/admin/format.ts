// src/admin/format.ts — formats des écrans d'administration, comme les ToString de Razor : « N0 » (entiers groupés),
// « N2 », « d » (date courte) et « g » (date et heure courtes, valeurs UTC suivies de « UTC »).
import type { Language } from '../i18n/messages'

export const count = (lang: Language, value: number | null | undefined) =>
  value == null ? '—' : new Intl.NumberFormat(lang, { maximumFractionDigits: 0 }).format(value)

export const decimal2 = (lang: Language, value: number | null | undefined) =>
  value == null ? '—' : new Intl.NumberFormat(lang, { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value)

/** Écart signé (« +12 », « -3 », « 0 ») : entier (« +#,0 »), 2 décimales (« +0.00 ») ou au plus 1 (pourcentage « +0.# »). */
export const signed = (lang: Language, value: number | null | undefined, minDigits = 0, maxDigits = minDigits) =>
  value == null ? '—' : new Intl.NumberFormat(lang, { signDisplay: 'exceptZero', minimumFractionDigits: minDigits, maximumFractionDigits: maxDigits }).format(value)

/** Date « yyyy-MM-dd » en date courte de la langue (12/6/2026, 06/12/2026, 6/12/2026). */
export const shortDate = (lang: Language, iso: string) =>
  new Intl.DateTimeFormat(lang, { year: 'numeric', month: 'numeric', day: 'numeric', timeZone: 'UTC' }).format(new Date(`${iso.slice(0, 10)}T00:00:00Z`))

/** Horodatage UTC en date et heure courtes, sans conversion de fuseau. */
export const shortDateTime = (lang: Language, timestamp: string) =>
  new Intl.DateTimeFormat(lang, { year: 'numeric', month: 'numeric', day: 'numeric', hour: 'numeric', minute: '2-digit', timeZone: 'UTC' })
    .format(new Date(timestamp.endsWith('Z') || /[+-]\d\d:\d\d$/.test(timestamp) ? timestamp : `${timestamp}Z`))
