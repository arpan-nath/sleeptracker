// src/forms/formUtils.ts — outils communs aux formulaires de saisie (suivi du sommeil #61, habitudes #62) :
// lecture des erreurs de l'API par champ, conversions de saisie, date du jour, ?edit=<id>.
import { ApiError } from '../api/apiFetch'
import type { MessageKey } from '../i18n/messages'

/** Erreurs affichées : une par champ (sous le champ) et la liste en tête du formulaire. */
export interface Errors<F extends string> {
  fields: Partial<Record<F, string>>
  form: string[]
}

export const noErrors = { fields: {}, form: [] } as const satisfies Errors<string>

type Translate = (key: MessageKey) => string

const unreachable: MessageKey = 'The server could not be reached. Check your connection, then try again.'

/**
 * Erreurs de l'API sous chaque champ : 400 (valeur illisible ou absente) et 422 (règles métier) avec leurs messages
 * localisés par le serveur ; 409 (date déjà saisie) sous la date. Une erreur sans champ connu va en tête du formulaire.
 * @param fields champs du formulaire, nommés comme le JSON de l'API
 * @param notSaved message de tête (« La nuit / La journée n'a pas été enregistrée… »)
 */
export function errorsFrom<F extends string>(
  error: unknown, fields: readonly F[], notSaved: MessageKey, t: Translate,
): Errors<F> {
  if (!(error instanceof ApiError)) return { fields: {}, form: [t(unreachable)] }
  const out: Partial<Record<F, string>> = {}
  const form = [t(notSaved)]
  if (error.status === 409) {
    if ((fields as readonly string[]).includes('date')) out['date' as F] = error.title ?? t(notSaved)
    else if (error.title) form.push(error.title)
    return { fields: out, form }
  }
  if (error.status !== 400 && error.status !== 422) return { fields: {}, form: [t(unreachable)] }
  for (const [name, messages] of Object.entries(error.fieldErrors)) {
    const message = messages[0]
    if (!message) continue
    if ((fields as readonly string[]).includes(name)) out[name as F] ??= message
    else form.push(message)
  }
  return { fields: out, form }
}

/** Texte d'un champ numérique : vide → null (signalé avant l'envoi), sinon le nombre saisi. */
export const toNumber = (text: string): number | null => (text.trim() === '' ? null : Number(text))

/** « 23:00 » (input type="time") → « 23:00:00 » (TimeOnly de l'API). */
export const withSeconds = (time: string) => (/^\d{2}:\d{2}$/.test(time) ? `${time}:00` : time)

/** Date locale du navigateur, si « aujourd'hui » de l'utilisateur (son fuseau) n'a pas pu être lu sur le serveur. */
export function browserToday(): string {
  const d = new Date()
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
}

/** ?edit=<id> de l'adresse, ou null. */
export function editIdFrom(search: string): number | null {
  const value = Number(new URLSearchParams(search).get('edit'))
  return Number.isInteger(value) && value > 0 ? value : null
}

export const prefersReducedMotion = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches

/** Identifiant du compteur de caractères d'un champ (CharacterCount), à ajouter à son aria-describedby. */
export const counterId = (fieldId: string) => `${fieldId}-counter`
