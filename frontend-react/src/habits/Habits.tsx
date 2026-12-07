// src/habits/Habits.tsx — habitudes de vie en React (issue #62) : mêmes contenus, classes et textes que /Tracking/Habits
// (Views/Habits/Index.cshtml), à partir de /api/habit-entries. Aucun calcul : le score d'habitudes vient du serveur.
// Différence avec Razor : la modification et la suppression se font sans recharger la page.
import habitsCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/habits.css?inline'
import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { getDashboard } from '../api/dashboard'
import {
  createHabitEntry, deleteHabitEntry, getHabitEntries, habitLimits, updateHabitEntry,
  type HabitEntry, type HabitEntryRequest,
} from '../api/habitEntries'
import { useScoreLive } from '../dashboard/useScoreLive'
import {
  browserToday, editIdFrom, errorsFrom, noErrors, prefersReducedMotion, toNumber, withSeconds, type Errors as FormErrors,
} from '../forms/formUtils'
import { ChartIcon, EditIcon, MoonIcon, TrashIcon } from '../forms/icons'
import Rating from '../forms/Rating'
import HabitLinks from './HabitLinks'
import Pagination from '../Pagination'
import { usePagination } from '../usePagination'
import { useI18n } from '../i18n/context'
import { localDate, localTime } from '../i18n/format'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink, navigate, navigationEvent } from '../router'
import saveFeedbackCss from '../forms/save-feedback.css?inline'
import { usePageStyles } from '../usePageStyles'

// ---------- Formulaire ----------

/** Champs du formulaire, nommés comme le JSON de l'API (les erreurs 400 et 422 arrivent avec ces noms). */
type Field = 'date' | 'caffeineLastTime' | 'alcoholDrinks' | 'screenMinutesBeforeBed' | 'exerciseMinutes' | 'napMinutes'
  | 'stressLevel' | 'notes'
const fieldOrder: Field[] = [
  'date', 'caffeineLastTime', 'alcoholDrinks', 'screenMinutesBeforeBed', 'exerciseMinutes', 'napMinutes', 'stressLevel', 'notes',
]
type Counter = 'alcoholDrinks' | 'screenMinutesBeforeBed' | 'exerciseMinutes' | 'napMinutes'

interface FormValues {
  id: number | null
  date: string
  /** « 15:30 » (input type="time") ; vide = pas de caféine ce jour-là. */
  caffeineLastTime: string
  /** Texte saisi : un champ vide reste vide (signalé avant l'envoi), il ne devient pas 0. */
  alcoholDrinks: string
  screenMinutesBeforeBed: string
  exerciseMinutes: string
  napMinutes: string
  stressLevel: number | null
  notes: string
}

/** Nouvelle journée : mêmes valeurs par défaut que HabitsController.Index (aujourd'hui, compteurs à 0, stress à choisir). */
const emptyForm = (today: string): FormValues => ({
  id: null, date: today, caffeineLastTime: '',
  alcoholDrinks: '0', screenMinutesBeforeBed: '0', exerciseMinutes: '0', napMinutes: '0',
  stressLevel: null, notes: '',
})

const formOf = (entry: HabitEntry): FormValues => ({
  id: entry.id,
  date: entry.date,
  caffeineLastTime: entry.caffeineLastTime?.slice(0, 5) ?? '',
  alcoholDrinks: String(entry.alcoholDrinks),
  screenMinutesBeforeBed: String(entry.screenMinutesBeforeBed),
  exerciseMinutes: String(entry.exerciseMinutes),
  napMinutes: String(entry.napMinutes),
  stressLevel: entry.stressLevel,
  notes: entry.notes ?? '',
})

/** À n'appeler qu'après missingFields : les compteurs et le stress sont renseignés. */
const toRequest = (form: FormValues): HabitEntryRequest => ({
  date: form.date,
  caffeineLastTime: form.caffeineLastTime === '' ? null : withSeconds(form.caffeineLastTime),
  alcoholDrinks: Number(form.alcoholDrinks),
  screenMinutesBeforeBed: Number(form.screenMinutesBeforeBed),
  exerciseMinutes: Number(form.exerciseMinutes),
  stressLevel: form.stressLevel!,
  napMinutes: Number(form.napMinutes),
  notes: form.notes.trim() === '' ? null : form.notes,
})

/** Messages de HabitEntryInputModel (vue Razor) ; les bornes sont vérifiées par le serveur (422, mêmes messages). */
const requiredMessages: Record<Exclude<Field, 'caffeineLastTime' | 'notes'>, MessageKey> = {
  date: 'Enter the date of the day.',
  alcoholDrinks: 'Enter the number of alcoholic drinks, between 0 and 20.',
  screenMinutesBeforeBed: 'Enter your screen time before bed, between 0 and 600 minutes.',
  exerciseMinutes: 'Enter your exercise time, between 0 and 600 minutes.',
  napMinutes: 'Enter your nap time, between 0 and 300 minutes.',
  stressLevel: 'Rate your stress level from 1 to 10.',
}
const counters: Counter[] = ['alcoholDrinks', 'screenMinutesBeforeBed', 'exerciseMinutes', 'napMinutes']

const notSaved: MessageKey = 'The day was not saved. Check the fields marked below.'

/**
 * Champs vides, et compteurs qui ne sont pas des nombres entiers : signalés avant l'envoi. Envoyés à l'API, ils
 * produiraient une erreur de conversion JSON technique et non traduite. Les bornes, la date future et la date déjà
 * saisie sont vérifiées par le serveur.
 */
function missingFields(form: FormValues, t: (key: MessageKey) => string): Errors | null {
  const fields: Partial<Record<Field, string>> = {}
  if (form.date.trim() === '') fields.date = t(requiredMessages.date)
  for (const field of counters) {
    const n = toNumber(form[field])
    if (n === null || !Number.isInteger(n)) fields[field] = t(requiredMessages[field])
  }
  if (form.stressLevel === null) fields.stressLevel = t(requiredMessages.stressLevel)
  return Object.keys(fields).length === 0 ? null : { fields, form: [t(notSaved)] }
}

type Entries = { status: 'loading' } | { status: 'error' } | { status: 'ready'; list: HabitEntry[] }
type Errors = FormErrors<Field>

// ---------- Page ----------

export default function Habits() {
  usePageStyles(habitsCss + saveFeedbackCss)
  const i18n = useI18n()
  const { t, dayLong } = i18n

  const [entries, setEntries] = useState<Entries>({ status: 'loading' })
  const historyPageSize = 7
  const list = entries.status === 'ready' ? entries.list : []
  const history = usePagination(list.length, historyPageSize)
  const [reload, setReload] = useState(0)
  const [today, setToday] = useState<string | null>(null)
  const [form, setForm] = useState<FormValues>(() => emptyForm(browserToday()))
  const [errors, setErrors] = useState<Errors>(noErrors)
  const [saving, setSaving] = useState(false)
  const [status, setStatus] = useState<{ text: string; error: boolean; placement?: 'form' | 'history' } | null>(null)
  // Une nouvelle confirmation dispose de ses propres cinq secondes ; les erreurs restent visibles.
  useEffect(() => {
    if (!status || status.error) return
    const timer = window.setTimeout(() => setStatus(null), 5000)
    return () => window.clearTimeout(timer)
  }, [status])

  const [pendingDelete, setPendingDelete] = useState<HabitEntry | null>(null)
  const [focusErrors, setFocusErrors] = useState(0)

  const formCard = useRef<HTMLElement>(null)
  const formEl = useRef<HTMLFormElement>(null)
  const dialog = useRef<HTMLDialogElement>(null)
  const deleteReturnId = useRef<number | null>(null)
  const loadedEditId = useRef<number | null>(null)
  const todayRef = useRef<string | null>(null)
  const entriesRef = useRef<HabitEntry[] | null>(null)

  /** Confirmation annoncée par les lecteurs d'écran : vider puis remplir, pour qu'un même texte soit relu. */
  const announce = useCallback((key: MessageKey, error = false, placement?: 'form' | 'history', ...args: Array<string | number>) => {
    setStatus(null)
    window.setTimeout(() => setStatus({ text: i18n.t(key, ...args), error, placement }), 50)
  }, [i18n])

  // « Aujourd'hui » dans le fuseau de l'utilisateur : date par défaut et date maximale, comme la vue Razor
  // Requête non annulée au démontage (réponse ignorée) : voir le chargement des journées plus bas
  useEffect(() => {
    let current = true
    getDashboard(7)
      .then((data) => {
        if (!current) return
        todayRef.current = data.today
        setToday(data.today)
        setForm((f) => (f.id === null && f.date === browserToday() ? { ...f, date: data.today } : f))
      })
      .catch(() => { /* date du navigateur ; le serveur refuse de toute façon une date future (422) */ })
    return () => { current = false }
  }, [])

  /**
   * ?edit=<id> (lien « Modifier », précédent / suivant) : la journée est chargée dans le formulaire ;
   * sans ?edit, retour à une nouvelle entrée. Appelé au chargement des journées et à chaque changement d'adresse.
   */
  const loadEditFromUrl = useCallback((list: HabitEntry[]) => {
    const id = editIdFrom(window.location.search)
    if (id === loadedEditId.current) return
    loadedEditId.current = id
    setErrors(noErrors)
    if (id === null) {
      setForm(emptyForm(todayRef.current ?? browserToday()))
      return
    }
    const entry = list.find((e) => e.id === id)
    if (entry) {
      setForm(formOf(entry))
      return
    }
    loadedEditId.current = null
    announce('This day no longer exists.')
    navigate(appRoutes.habits, { replace: true })
  }, [announce])

  // Journées de l'utilisateur ; rechargées après chaque enregistrement et à chaque score recalculé.
  // Un rechargement qui en remplace un autre (enregistrement suivi du message ScoreUpdated, double montage de
  // StrictMode) n'annule pas la requête en cours : sa réponse est simplement ignorée. Annulée, elle lèverait une
  // TaskCanceledException côté serveur, sans effet mais qui arrête le débogueur de Visual Studio.
  useEffect(() => {
    let current = true
    getHabitEntries()
      .then((list) => {
        if (!current) return
        entriesRef.current = list
        setEntries({ status: 'ready', list })
        loadEditFromUrl(list)
      })
      .catch((error: unknown) => {
        if (!current) return
        console.warn('Journées indisponibles', error instanceof ApiError ? error.status : error)
        setEntries((state) => (state.status === 'ready' ? state : { status: 'error' }))
      })
    return () => { current = false }
    // Pas de rechargement des journées quand loadEditFromUrl change (langue) : seule l'adresse compte
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [reload])

  useEffect(() => {
    const onChange = () => { if (entriesRef.current) loadEditFromUrl(entriesRef.current) }
    window.addEventListener('popstate', onChange)
    window.addEventListener(navigationEvent, onChange)
    return () => {
      window.removeEventListener('popstate', onChange)
      window.removeEventListener(navigationEvent, onChange)
    }
  }, [loadEditFromUrl])

  // Score d'habitudes recalculé (nuit ou journée enregistrée ailleurs) : les journées sont relues auprès du serveur
  useScoreLive(useCallback(() => setReload((n) => n + 1), []))

  // Après un enregistrement refusé : focus sur le premier champ en erreur
  useEffect(() => {
    if (focusErrors === 0 || !formEl.current) return
    const invalid = formEl.current.querySelector<HTMLElement>('[aria-invalid="true"]')
    const target = invalid?.matches('[role="radiogroup"]') ? invalid.querySelector<HTMLElement>('input') : invalid
    ;(target ?? formEl.current.querySelector<HTMLElement>('[data-st-form-error]'))?.focus()
  }, [focusErrors])

  const set = <K extends keyof FormValues>(key: K, value: FormValues[K]) => setForm((f) => ({ ...f, [key]: value }))

  /** « Modifier » : l'adresse passe à ?edit=<id> (le lien s'en charge), puis le formulaire vient à l'écran. */
  const showForm = () => {
    setStatus(null)
    formCard.current?.scrollIntoView({ behavior: prefersReducedMotion() ? 'auto' : 'smooth', block: 'start' })
    formEl.current?.querySelector<HTMLInputElement>('input[name="date"]')?.focus({ preventScroll: true })
  }

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (saving) return
    const missing = missingFields(form, (key) => i18n.t(key))
    if (missing) {
      setStatus(null)
      setErrors(missing)
      setFocusErrors((n) => n + 1)
      return
    }
    setSaving(true)
    setStatus(null)
    try {
      const request = toRequest(form)
      if (form.id === null) await createHabitEntry(request)
      else await updateHabitEntry(form.id, request)
      const updated = form.id !== null
      setErrors(noErrors)
      setForm(emptyForm(today ?? browserToday()))
      if (updated) navigate(appRoutes.habits, { replace: true })
      setReload((n) => n + 1)
      if (!updated) history.setPage(1)
      announce(updated ? 'Day updated.' : 'Day saved.', false, 'form')
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) {
        // Journée supprimée entre-temps (autre onglet, page Razor)
        setErrors(noErrors)
        navigate(appRoutes.habits, { replace: true })
        setReload((n) => n + 1)
        announce('This day no longer exists.')
      } else {
        setErrors(errorsFrom(error, fieldOrder, notSaved, (key) => i18n.t(key)))
        setFocusErrors((n) => n + 1)
      }
    } finally {
      setSaving(false)
    }
  }

  // ---------- Suppression ----------

  const askDelete = (entry: HabitEntry) => {
    deleteReturnId.current = entry.id
    setPendingDelete(entry)
    dialog.current?.showModal()
  }

  const onDialogClose = () => {
    setPendingDelete(null)
    // Fermeture (Annuler, Échap) : le focus revient au bouton « Supprimer » de la journée, si elle existe encore
    const id = deleteReturnId.current
    deleteReturnId.current = null
    const button = id === null ? null : document.querySelector<HTMLButtonElement>(`[data-st-delete="${id}"]`)
    ;(button ?? document.getElementById('st-history-title'))?.focus()
  }

  const confirmDelete = async () => {
    const entry = pendingDelete
    if (!entry) return
    try {
      await deleteHabitEntry(entry.id)
      announce('The day of {0} was deleted.', false, 'history', dayLong(entry.date))
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) announce('This day no longer exists.', false, 'history')
      else {
        dialog.current?.close()
        announce('The server could not be reached. Check your connection, then try again.', true, 'history')
        return
      }
    }
    deleteReturnId.current = null
    dialog.current?.close()
    if (form.id === entry.id) navigate(appRoutes.habits, { replace: true })
    setReload((n) => n + 1)
  }

  // ---------- Rendu ----------

  const isEditing = form.id !== null
  const editedEntry = list.find((entry) => entry.id === form.id)
  const formMaxDate = editedEntry && (!today || editedEntry.date > today) ? editedEntry.date : today
  const latest = list.find((e) => e.habitScore !== null) ?? null
  const editedDay = isEditing && form.date ? dayLong(form.date) : null
  const hasErrors = errors.form.length > 0 || Object.keys(errors.fields).length > 0

  // Aide et message d'erreur reliés au champ (aria-describedby), comme la vue Razor
  const err = (field: Field) => errors.fields[field]
  const invalid = (field: Field) => (err(field) ? true : undefined)
  const describedBy = (field: Field, errorId: string, helpId?: string) =>
    [helpId, err(field) ? errorId : null].filter(Boolean).join(' ') || undefined
  const errorText = (field: Field, id: string) => err(field) && <p className="st-error" id={id}>{err(field)}</p>

  const counter = (field: Counter, id: string, label: MessageKey, max: number, help?: MessageKey) => (
    <div className="st-field">
      <label className="form-label" htmlFor={`st-${id}`}>{t(label)}</label>
      <input className="form-control" type="number" id={`st-${id}`} name={field} required
             min={0} max={max} step={1} inputMode="numeric"
             value={form[field]} onChange={(e) => set(field, e.target.value)}
             aria-invalid={invalid(field)}
             aria-describedby={describedBy(field, `st-${id}-error`, help && `st-${id}-help`)} />
      {help && <p className="st-help" id={`st-${id}-help`}>{t(help)}</p>}
      {errorText(field, `st-${id}-error`)}
    </div>
  )

  return (
    <div className="container-xxl st-habits">

      <header className="st-habits__head">
        <div>
          <h1 className="st-habits__title">{t('My habits')}</h1>
          <p className="st-habits__sub">{t('One entry per day: caffeine, alcohol, screens, exercise, stress and naps.')}</p>
        </div>
        <nav className="st-habits__links" aria-label={t('Related pages')}>
          <a className="btn btn-st-ghost" href={appRoutes.tracking} onClick={(e) => followLink(e, appRoutes.tracking)}>
            <MoonIcon />
            {t('Sleep tracking')}
          </a>
          <a className="btn btn-st-ghost" href={appRoutes.dashboard} onClick={(e) => followLink(e, appRoutes.dashboard)}>
            <ChartIcon />
            {t('Dashboard')}
          </a>
        </nav>
      </header>

      {/* Toujours présent (vide au repos) : les confirmations y sont annoncées */}
      <p className={status && !status.placement ? `st-status${status.error ? ' st-status--error' : ''}` : 'visually-hidden'} role="status">
        {!status?.placement ? status?.text : null}
      </p>

      <div className="st-habits__layout">

        {/* ===================== FORMULAIRE (saisie et modification) ===================== */}
        <section ref={formCard} className={`st-card st-habit-form${isEditing ? ' is-editing' : ''}`} id="st-form-card"
                 aria-labelledby="st-form-title">
          <h2 className="st-card__title" id="st-form-title">
            {editedDay === null ? t('New entry') : t('Edit the day of {0}', editedDay)}
          </h2>

          {editedEntry?.recordedTimeZoneId && (
            <p className="st-help">{t('Time zone for this entry: {0}', editedEntry.recordedTimeZoneId)}</p>
          )}

          {hasErrors && (
            <div className="st-status st-status--error" role="alert" tabIndex={-1} data-st-form-error>
              {errors.form.map((message) => <p className="m-0" key={message}>{message}</p>)}
            </div>
          )}

          <form ref={formEl} noValidate onSubmit={(e) => void submit(e)}>
            <div className="st-fields">
              <div className="st-field">
                <label className="form-label" htmlFor="st-date">{t('Date')}</label>
                <input className="form-control" type="date" id="st-date" name="date" required
                       value={form.date} max={formMaxDate ?? undefined} onChange={(e) => set('date', e.target.value)}
                       aria-invalid={invalid('date')} aria-describedby={describedBy('date', 'st-date-error')} />
                {errorText('date', 'st-date-error')}
              </div>
              <div className="st-field">
                <label className="form-label" htmlFor="st-caffeine">{t('Last caffeine')}</label>
                <input className="form-control" type="time" id="st-caffeine" name="caffeineLastTime"
                       value={form.caffeineLastTime} onChange={(e) => set('caffeineLastTime', e.target.value)}
                       aria-invalid={invalid('caffeineLastTime')}
                       aria-describedby={describedBy('caffeineLastTime', 'st-caffeine-error', 'st-caffeine-help')} />
                <p className="st-help" id="st-caffeine-help">{t('Leave empty if you had no caffeine.')}</p>
                {errorText('caffeineLastTime', 'st-caffeine-error')}
              </div>
              {counter('alcoholDrinks', 'alcohol', 'Alcoholic drinks', habitLimits.maxAlcoholDrinks,
                'Number of drinks (beer, glass of wine, shot), from 0 to 20.')}
              {counter('screenMinutesBeforeBed', 'screen', 'Screens before bed (min)', habitLimits.maxScreenMinutes)}
              {counter('exerciseMinutes', 'exercise', 'Exercise (min)', habitLimits.maxExerciseMinutes)}
              {counter('napMinutes', 'nap', 'Naps (min)', habitLimits.maxNapMinutes)}
            </div>

            <Rating id="stress" name="stressLevel" legend={t('Stress level')} value={form.stressLevel}
                    onChange={(v) => set('stressLevel', v)} low={t('1 · very calm')} high={t('10 · very stressed')}
                    error={err('stressLevel')} />

            <div className="st-field">
              <label className="form-label" htmlFor="st-notes">
                {t('Notes')} <span className="st-optional">{t('(optional)')}</span>
              </label>
              <textarea className="form-control" id="st-notes" name="notes" rows={3} maxLength={habitLimits.maxNotesLength}
                        value={form.notes} onChange={(e) => set('notes', e.target.value)}
                        aria-invalid={invalid('notes')} aria-describedby={describedBy('notes', 'st-notes-error')} />
              {errorText('notes', 'st-notes-error')}
            </div>

            <div className="st-form-actions">
              <button type="submit" className="btn btn-st" disabled={saving} aria-disabled={saving || undefined}>
                {saving ? t('Saving…') : isEditing ? t('Save changes') : t('Save this day')}
              </button>
              {isEditing && (
                <a className="btn btn-st-ghost" href={appRoutes.habits} onClick={(e) => followLink(e, appRoutes.habits)}>
                  {t('Cancel')}
                </a>
              )}
            </div>
            <p className="st-save-feedback" role="status" aria-live="polite" aria-atomic="true">
              {status?.placement === 'form' ? status.text : ''}
            </p>
          </form>
        </section>

        <div className="st-habits__side">

          {/* ===================== SCORE D'HABITUDES (informatif, séparé du Score de Sommeil) ===================== */}
          <section className="st-card st-habit-score" aria-labelledby="st-score-title">
            <div className="st-card__head">
              <h2 className="st-card__title" id="st-score-title">{t('Habit score')}</h2>
              <span className="st-chip">{t('Informational')}</span>
            </div>
            {latest ? (
              <>
                <p className="st-habit-score__value">{latest.habitScore}<small>/100</small></p>
                <p className="st-card__note">
                  {t('Calculated for {0} from your habits.', dayLong(latest.date))}{' '}
                  {t('It does not count in your Sleep Score.')}
                </p>
                <a className="st-link" href={appRoutes.dashboard} onClick={(e) => followLink(e, appRoutes.dashboard)}>
                  {t('View my trends')}
                </a>
              </>
            ) : (
              <>
                <p className="st-habit-score__pending">{t('Not calculated yet')}</p>
                <p className="st-card__note">
                  {t('Your habit score is calculated when a night is also recorded for the same date.')}{' '}
                  {t('It does not count in your Sleep Score.')}
                </p>
              </>
            )}
          </section>

          {/* ===================== LIENS HABITUDES → SCORE (évolution #55) ===================== */}
          <HabitLinks version={reload} />

          {/* ===================== HISTORIQUE ===================== */}
          <section className="st-card st-history" aria-labelledby="st-history-title">
            <div className="st-card__head">
              <h2 className="st-card__title" id="st-history-title" tabIndex={-1}>{t('History')}</h2>
              {list.length > 0 && (
                <span className="st-chip">{list.length === 1 ? t('{0} day', 1) : t('{0} days', list.length)}</span>
              )}
            </div>

            <p className={`st-save-feedback st-save-feedback--deletion${status?.placement === 'history' && status.error ? ' st-save-feedback--error' : ''}`}
               role="status" aria-live="polite" aria-atomic="true">
              {status?.placement === 'history' ? status.text : ''}
            </p>

            <Pagination page={history.page} pageCount={history.pageCount} setPage={history.setPage} />

            {entries.status === 'loading' && <p className="st-habits__state" role="status">{t('Loading your days…')}</p>}
            {entries.status === 'error' && (
              <div className="st-habits__state st-habits__state--error" role="alert">
                <p>{t('Your days could not be loaded. Check your connection, then try again.')}</p>
                <button type="button" className="btn btn-st-ghost"
                        onClick={() => { setEntries({ status: 'loading' }); setReload((n) => n + 1) }}>
                  {t('Try again')}
                </button>
              </div>
            )}
            {entries.status === 'ready' && list.length === 0 && (
              <div className="st-empty">
                <span className="st-empty__icon" aria-hidden="true">
                  <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
                       strokeLinecap="round" strokeLinejoin="round"><rect x="3" y="4" width="18" height="18" rx="2" /><path d="M16 2v4M8 2v4M3 10h18" /></svg>
                </span>
                <p className="st-empty__title">{t('Record your habits for today')}</p>
                <p className="st-empty__text">
                  {t('Fill in the form to note your first day. Your history and your habit score will then appear here.')}
                </p>
              </div>
            )}
            {list.length > 0 && (
              <ol className="st-entries list-unstyled">
                {list.slice(history.offset, history.offset + historyPageSize).map((entry) => (
                  <Entry key={entry.id} entry={entry} editing={entry.id === form.id}
                         onEdit={showForm} onDelete={() => askDelete(entry)} />
                ))}
              </ol>
            )}
          </section>
        </div>
      </div>

      <p className="st-disclaimer">{t('SleepTrack provides tracking and information, never a medical diagnosis.')}</p>

      {/* Confirmation de suppression */}
      <dialog ref={dialog} className="st-dialog" aria-labelledby="st-delete-title" aria-describedby="st-delete-text"
              onClose={onDialogClose}>
        <h2 className="st-dialog__title" id="st-delete-title">{t('Delete this entry?')}</h2>
        <p className="st-dialog__text" id="st-delete-text">
          {pendingDelete && t('The entry of {0} will be permanently deleted.', dayLong(pendingDelete.date))}
        </p>
        <div className="st-dialog__actions">
          <button type="button" className="btn btn-st-ghost" onClick={() => dialog.current?.close()}>
            {t('Cancel')}
          </button>
          <button type="button" className="btn btn-danger" onClick={() => void confirmDelete()}>{t('Delete')}</button>
        </div>
      </dialog>
    </div>
  )
}

/** Une journée de l'historique. */
function Entry({ entry, editing, onEdit, onDelete }: {
  entry: HabitEntry
  editing: boolean
  onEdit: () => void
  onDelete: () => void
}) {
  const { t, lang, duration, dayLong } = useI18n()
  const day = dayLong(entry.date)
  // Heure courte de la langue, comme ToString("t") dans la vue Razor (fr « 15:30 », en « 3:30 PM », es « 15:30 »)
  const time = useMemo(() => new Intl.DateTimeFormat(lang, { hour: lang === 'fr' ? '2-digit' : 'numeric', minute: '2-digit' }), [lang])
  const clock = (value: string) => {
    const [h, m] = value.split(':').map(Number)
    return time.format(new Date(2000, 0, 1, h, m))
  }
  const caffeineDate = localDate(entry.displayCaffeineLastTime, entry.date)
  const caffeineTime = entry.caffeineLastTime ? clock(localTime(entry.displayCaffeineLastTime, entry.caffeineLastTime)) : null
  const minutes = (value: number, none: MessageKey) => (value === 0 ? t(none) : duration(value))
  const drinks = entry.alcoholDrinks === 0
    ? t('No drinks')
    : t(entry.alcoholDrinks === 1 ? '{0} drink' : '{0} drinks', entry.alcoholDrinks)
  const editUrl = appRoutes.editDay(entry.id)
  return (
    <li className={`st-entry${editing ? ' is-editing' : ''}`}>
      <div className="st-entry__head">
        <h3 className="st-entry__date">{day}</h3>
        <div className="st-entry__actions">
          <a className="btn st-entry__btn" href={editUrl} aria-label={t('Edit the day of {0}', day)}
             onClick={(e) => { followLink(e, editUrl); if (e.defaultPrevented) onEdit() }}>
            <EditIcon />
            {t('Edit')}
          </a>
          <button type="button" className="btn st-entry__btn st-entry__btn--danger" data-st-delete={entry.id}
                  aria-label={t('Delete the day of {0}', day)} onClick={onDelete}>
            <TrashIcon />
            {t('Delete')}
          </button>
        </div>
      </div>
      <dl className="st-entry__stats">
        <div className="st-entry__score">
          <dt>{t('Habit score')}</dt>
          <dd>
            {entry.habitScore !== null
              ? <>{entry.habitScore}<small>/100</small></>
              : <span className="st-entry__pending">{t('Not calculated yet')}</span>}
          </dd>
        </div>
        <div>
          <dt>{t('Last caffeine')}</dt>
          <dd>{caffeineTime === null ? t('No caffeine') : caffeineDate === entry.date ? caffeineTime : dayLong(caffeineDate) + ' · ' + caffeineTime}</dd>
        </div>
        <div><dt>{t('Alcohol')}</dt><dd>{drinks}</dd></div>
        <div><dt>{t('Screens before bed')}</dt><dd>{minutes(entry.screenMinutesBeforeBed, 'None')}</dd></div>
        <div><dt>{t('Exercise')}</dt><dd>{minutes(entry.exerciseMinutes, 'None')}</dd></div>
        <div><dt>{t('Stress')}</dt><dd>{entry.stressLevel}<small>/10</small></dd></div>
        <div><dt>{t('Naps')}</dt><dd>{minutes(entry.napMinutes, 'No nap')}</dd></div>
      </dl>
      {entry.notes && <p className="st-entry__notes">{entry.notes}</p>}
    </li>
  )
}
