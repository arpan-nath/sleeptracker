// src/profile/supportCommon.ts — libellés, pastilles et dates communs aux écrans d'assistance (issue #109), comme
// Services/Support/SupportText.cs côté Razor.
import supportCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/support.css?inline'
import type { SupportStatus, SupportTopic } from '../api/support'
import type { Language, MessageKey } from '../i18n/messages'
import { usePageStyles } from '../usePageStyles'

export { supportCss }

export function useSupportStyles(): void {
  usePageStyles(supportCss)
}

export const topicKey = (topic: SupportTopic): MessageKey => topic

export const statusKey = (status: SupportStatus, staff: boolean): MessageKey =>
  status === 'Open' ? 'Open' : status === 'AwaitingUser' ? (staff ? 'Awaiting user' : 'Awaiting your reply') : 'Resolved'

/** Ouverte = action attendue (marque), en attente = information (données), résolue = contour. */
export const chipClass = (status: SupportStatus) =>
  status === 'Open' ? 'st-chip--pending' : status === 'AwaitingUser' ? 'st-chip--ok' : 'st-chip--outline'

const asUtc = (timestamp: string) => new Date(timestamp.endsWith('Z') || /[+-]\d\d:\d\d$/.test(timestamp) ? timestamp : `${timestamp}Z`)

/** Date et heure dans le fuseau du navigateur (espace usager). */
export const localDateTime = (lang: Language, timestamp: string) =>
  new Intl.DateTimeFormat(lang, { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }).format(asUtc(timestamp))

/** Date et heure UTC, suivies de « UTC » dans la vue (administration, comme les autres listes). */
export const utcDateTime = (lang: Language, timestamp: string) =>
  new Intl.DateTimeFormat(lang, { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit', timeZone: 'UTC' }).format(asUtc(timestamp))

/** Période d'un rapport (« 1 nov. 2026 – 30 nov. 2026 »). */
export const reportRange = (lang: Language, start: string, end: string) => {
  const day = (iso: string) => new Intl.DateTimeFormat(lang, { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })
    .format(new Date(`${iso.slice(0, 10)}T00:00:00Z`))
  return `${day(start)} – ${day(end)}`
}
