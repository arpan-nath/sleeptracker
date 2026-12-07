// src/tracking/Tracking.tsx — suivi du sommeil en React (issue #61) : mêmes contenus, classes et textes que /Tracking
// (Views/Tracking/Index.cshtml et _Duration.cshtml), à partir de /api/sleep-entries. Aucun calcul : durées et scores
// viennent du serveur. Différence avec Razor : la modification et la suppression se font sans recharger la page.
import trackingCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/tracking.css?inline'
import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { getDashboard } from '../api/dashboard'
import {
  createSleepEntry, deleteSleepEntry, getSleepDuration, getSleepEntries, sleepLimits, updateSleepEntry,
  type SleepDuration, type SleepEntry, type SleepEntryRequest,
} from '../api/sleepEntries'
import { useScoreLive } from '../dashboard/useScoreLive'
import {
  browserToday, editIdFrom, errorsFrom, noErrors, prefersReducedMotion, toNumber, withSeconds, type Errors as FormErrors,
} from '../forms/formUtils'
import { CalendarIcon, ChartIcon, EditIcon, TrashIcon } from '../forms/icons'
import Rating from '../forms/Rating'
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
type Field = 'date' | 'bedtime' | 'wakeTime' | 'sleepOnsetMinutes' | 'awakenings' | 'qualityRating' | 'refreshmentRating' | 'notes'
const fieldOrder: Field[] = ['date', 'bedtime', 'wakeTime', 'sleepOnsetMinutes', 'awakenings', 'qualityRating', 'refreshmentRating', 'notes']

interface FormValues {
  id: number | null
  date: string
  /** « 23:00 » (valeur d'un input type="time") */
  bedtime: string
  wakeTime: string
  /** Texte saisi : un champ vide reste vide (le serveur le signale), il ne devient pas 0. */
  sleepOnsetMinutes: string
  awakenings: string
  qualityRating: number | null
  refreshmentRating: number | null
  notes: string
}

/** Nouvelle nuit : mêmes valeurs par défaut que TrackingController.Index (réveil aujourd'hui, 23:00 → 07:00). */
const emptyForm = (today: string): FormValues => ({
  id: null, date: today, bedtime: '23:00', wakeTime: '07:00',
  sleepOnsetMinutes: '', awakenings: '', qualityRating: null, refreshmentRating: null, notes: '',
})

/** « 23:00:00 » → « 23:00 » ; les secondes non nulles (heure saisie par l'API) sont conservées. */
const timeOf = (value: string) => (value.length > 5 && !value.endsWith(':00') ? value.slice(0, 8) : value.slice(0, 5))

const formOf = (entry: SleepEntry): FormValues => ({
  id: entry.id,
  date: entry.date,
  bedtime: timeOf(entry.bedtime),
  wakeTime: timeOf(entry.wakeTime),
  sleepOnsetMinutes: String(entry.sleepOnsetMinutes),
  awakenings: String(entry.awakenings),
  qualityRating: entry.qualityRating,
  refreshmentRating: entry.refreshmentRating,
  notes: entry.notes ?? '',
})

/** Date de la veille (« 2026-11-29 » pour « 2026-11-30 »), sans dépendre du fuseau du navigateur. */
const dayBefore = (iso: string) => {
  const d = new Date(`${iso}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() - 1)
  return d.toISOString().slice(0, 10)
}

/**
 * Saisie express (« comme hier », #52) : nouvelle nuit à `date` avec les valeurs de la veille, comme
 * ExpressEntryDto.ToCommand côté serveur. Les notes ne sont pas reprises : elles décrivent une nuit précise.
 */
const expressForm = (previous: SleepEntry, date: string): FormValues => ({ ...formOf(previous), id: null, date, notes: '' })

/** Formulaire encore vierge (valeurs par défaut d'une nouvelle nuit) : la carte express ne peut écraser aucun brouillon. */
const isPristine = (form: FormValues, today: string) => {
  const empty = emptyForm(today)
  return (Object.keys(empty) as Array<keyof FormValues>).every((key) => form[key] === empty[key])
}

const toRequest = (form: FormValues): SleepEntryRequest => ({
  date: form.date,
  bedtime: withSeconds(form.bedtime),
  wakeTime: withSeconds(form.wakeTime),
  sleepOnsetMinutes: toNumber(form.sleepOnsetMinutes),
  awakenings: toNumber(form.awakenings),
  qualityRating: form.qualityRating,
  refreshmentRating: form.refreshmentRating,
  notes: form.notes.trim() === '' ? null : form.notes,
})

/**
 * Champs laissés vides : signalés avant l'envoi, avec les messages de SleepEntryInputModel (vue Razor). Envoyé à l'API,
 * un champ entier vide produit une erreur de conversion JSON technique et non traduite. Le reste (bornes, date future,
 * durée impossible, date déjà saisie) est vérifié par le serveur.
 */
const requiredMessages: Record<Exclude<Field, 'notes'>, MessageKey> = {
  date: 'Enter the date of the night.',
  bedtime: 'Enter your bedtime.',
  wakeTime: 'Enter your wake-up time.',
  sleepOnsetMinutes: 'Enter how long it took you to fall asleep, between 0 and 300 minutes.',
  awakenings: 'Enter the number of awakenings, between 0 and 20.',
  qualityRating: 'Rate your sleep quality from 1 to 10.',
  refreshmentRating: 'Rate how rested you felt from 1 to 10.',
}

function missingFields(form: FormValues, t: (key: MessageKey) => string): Errors | null {
  const fields: Partial<Record<Field, string>> = {}
  for (const field of Object.keys(requiredMessages) as Array<keyof typeof requiredMessages>) {
    const value = form[field]
    if (value === null || String(value).trim() === '') fields[field] = t(requiredMessages[field])
  }
  return Object.keys(fields).length === 0
    ? null
    : { fields, form: [t('The night was not saved. Check the fields marked below.')] }
}

/**
 * Temps d'endormissement et réveils hors bornes (ou non entiers), signalés pendant la saisie sous le champ, avec les
 * messages du serveur. L'aperçu de la durée n'est pas calculé tant qu'une valeur est hors bornes : il ne doit jamais
 * montrer un calcul fait avec une autre valeur que celle saisie.
 */
function rangeErrors(form: FormValues, t: (key: MessageKey) => string): Partial<Record<Field, string>> {
  const out: Partial<Record<Field, string>> = {}
  const check = (field: 'sleepOnsetMinutes' | 'awakenings', max: number) => {
    const n = toNumber(form[field])
    if (n !== null && (!Number.isInteger(n) || n < 0 || n > max)) out[field] = t(requiredMessages[field])
  }
  check('sleepOnsetMinutes', sleepLimits.maxSleepOnsetMinutes)
  check('awakenings', sleepLimits.maxAwakenings)
  return out
}

type Entries = { status: 'loading' } | { status: 'error' } | { status: 'ready'; list: SleepEntry[] }
type Preview = null | { duration: SleepDuration; estimate: boolean }
type Errors = FormErrors<Field>

// ---------- Page ----------

export default function Tracking() {
  usePageStyles(trackingCss + saveFeedbackCss)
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

  const [preview, setPreview] = useState<Preview>(null)
  const [previewLoading, setPreviewLoading] = useState(false)
  const [pendingDelete, setPendingDelete] = useState<SleepEntry | null>(null)
  const [focusErrors, setFocusErrors] = useState(0)
  /** Date de la nuit dont les valeurs ont prérempli le formulaire (« Ajuster avant d'enregistrer ») ; null sinon. */
  const [prefilledFrom, setPrefilledFrom] = useState<string | null>(null)

  const formCard = useRef<HTMLElement>(null)
  const formEl = useRef<HTMLFormElement>(null)
  const prefilledNote = useRef<HTMLDivElement>(null)
  const focusPrefilledNote = useRef(false)
  /** Formulaire affiché, relu après une requête pour ne pas écraser ce qui a changé pendant l'attente. */
  const formRef = useRef(form)
  useEffect(() => { formRef.current = form }, [form])
  const dialog = useRef<HTMLDialogElement>(null)
  const deleteReturnId = useRef<number | null>(null)
  const loadedEditId = useRef<number | null>(null)
  const todayRef = useRef<string | null>(null)
  const entriesRef = useRef<SleepEntry[] | null>(null)
  /** Garde synchrone contre le double-clic dans la même frame (avant le re-render de `saving`). */
  const savingRef = useRef(false)

  /** Confirmation annoncée par les lecteurs d'écran : vider puis remplir, pour qu'un même texte soit relu. */
  const announce = useCallback((key: MessageKey, error = false, placement?: 'form' | 'history', ...args: Array<string | number>) => {
    setStatus(null)
    window.setTimeout(() => setStatus({ text: i18n.t(key, ...args), error, placement }), 50)
  }, [i18n])

  // « Aujourd'hui » dans le fuseau de l'utilisateur : date par défaut et date maximale, comme la vue Razor
  // Requête non annulée au démontage (réponse ignorée) : voir le chargement des nuits plus bas
  // Relue au retour sur l'onglet : le lendemain matin, la nouvelle nuit (et la carte « Comme hier ? ») est proposée
  useEffect(() => {
    let current = true
    let latest = 0
    const load = () => {
      // Seule la dernière requête compte : une réponse plus ancienne (autour de minuit) ne ramène pas la veille
      const request = ++latest
      return getDashboard(7)
        .then((data) => {
          if (!current || request !== latest) return
          const previous = todayRef.current
          todayRef.current = data.today
          setToday(data.today)
          // Seule une nouvelle nuit encore vierge change de date : un brouillon n'est jamais modifié
          // (même objet si rien ne change : une requête en attente compare le formulaire par identité)
          setForm((f) => (f.id === null && f.date !== data.today
            && (previous === null ? f.date === browserToday() : f.date === previous && isPristine(f, previous))
            ? { ...f, date: data.today }
            : f))
        })
        .catch(() => { /* date du navigateur ; le serveur refuse de toute façon une date future (422) */ })
    }
    void load()
    // Au retour sur l'onglet : date du jour et nuits relues (une notification en direct a pu être manquée)
    const onVisible = () => {
      if (document.visibilityState !== 'visible') return
      void load()
      setReload((n) => n + 1)
    }
    document.addEventListener('visibilitychange', onVisible)
    return () => {
      current = false
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [])

  /**
   * ?edit=<id> (lien « Modifier », tableau de bord, précédent / suivant) : la nuit est chargée dans le formulaire ;
   * sans ?edit, retour à une nouvelle entrée. Appelé au chargement des nuits et à chaque changement d'adresse.
   */
  const loadEditFromUrl = useCallback((list: SleepEntry[]) => {
    const id = editIdFrom(window.location.search)
    if (id === loadedEditId.current) return
    loadedEditId.current = id
    setErrors(noErrors)
    setPrefilledFrom(null)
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
    announce('This night no longer exists.')
    navigate(appRoutes.tracking, { replace: true })
  }, [announce])

  // Nuits de l'utilisateur ; rechargées après chaque enregistrement et à chaque score recalculé.
  // Un rechargement qui en remplace un autre (enregistrement suivi du message ScoreUpdated, double montage de
  // StrictMode) n'annule pas la requête en cours : sa réponse est simplement ignorée. Annulée, elle lèverait une
  // TaskCanceledException côté serveur, sans effet mais qui arrête le débogueur de Visual Studio.
  useEffect(() => {
    let current = true
    getSleepEntries()
      .then((list) => {
        if (!current) return
        entriesRef.current = list
        setEntries({ status: 'ready', list })
        loadEditFromUrl(list)
      })
      .catch((error: unknown) => {
        if (!current) return
        console.warn('Nuits indisponibles', error instanceof ApiError ? error.status : error)
        setEntries((state) => (state.status === 'ready' ? state : { status: 'error' }))
      })
    return () => { current = false }
    // Pas de rechargement des nuits quand loadEditFromUrl change (langue) : seule l'adresse compte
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

  useScoreLive(useCallback(() => setReload((n) => n + 1), []))

  // Aperçu « Durée réelle » recalculé par le serveur pendant la saisie (300 ms après la dernière frappe)
  const { bedtime, wakeTime, sleepOnsetMinutes, awakenings } = form
  const hasPreview = useRef(false)
  useEffect(() => {
    if (!bedtime || !wakeTime) return // aperçu « à compléter », sans appel au serveur
    const onset = toNumber(sleepOnsetMinutes) ?? 0
    const count = toNumber(awakenings) ?? 0
    // Valeur hors bornes : pas d'aperçu (le champ affiche déjà l'erreur), jamais un calcul avec une valeur ramenée aux bornes
    if (!Number.isInteger(onset) || onset < 0 || onset > sleepLimits.maxSleepOnsetMinutes) return
    if (!Number.isInteger(count) || count < 0 || count > sleepLimits.maxAwakenings) return
    // Champ vide : compté comme 0, et l'aperçu s'intitule « Durée estimée »
    const estimate = sleepOnsetMinutes.trim() === '' || awakenings.trim() === ''
    const controller = new AbortController()
    const timer = window.setTimeout(() => {
      setPreviewLoading(true)
      getSleepDuration({
        bedtime, wakeTime,
        sleepOnsetMinutes: onset,
        awakenings: count,
      }, controller.signal)
        .then((duration) => {
          hasPreview.current = true
          setPreview({ duration, estimate })
        })
        .catch(() => { /* hors ligne ou requête remplacée : on garde le dernier aperçu */ })
        .finally(() => { if (!controller.signal.aborted) setPreviewLoading(false) })
    }, hasPreview.current ? 300 : 0)
    return () => {
      window.clearTimeout(timer)
      controller.abort()
    }
  }, [bedtime, wakeTime, sleepOnsetMinutes, awakenings])

  // Après un enregistrement refusé : focus sur le premier champ en erreur
  useEffect(() => {
    if (focusErrors === 0 || !formEl.current) return
    const invalid = formEl.current.querySelector<HTMLElement>('[aria-invalid="true"]')
    const target = invalid?.matches('[role="radiogroup"]') ? invalid.querySelector<HTMLElement>('input') : invalid
    // Le résumé des erreurs est rendu avant le <form> : cherché dans la carte du formulaire
    ;(target ?? formCard.current?.querySelector<HTMLElement>('[data-st-form-error]'))?.focus()
  }, [focusErrors])

  const set = <K extends keyof FormValues>(key: K, value: FormValues[K]) => setForm((f) => ({ ...f, [key]: value }))

  /** « Modifier » : l'adresse passe à ?edit=<id> (le lien s'en charge), puis le formulaire vient à l'écran. */
  const showForm = () => {
    setStatus(null)
    formCard.current?.scrollIntoView({ behavior: prefersReducedMotion() ? 'auto' : 'smooth', block: 'start' })
    formEl.current?.querySelector<HTMLInputElement>('input[name="date"]')?.focus({ preventScroll: true })
  }

  /**
   * Nuit enregistrée ajoutée tout de suite à l'historique, avant le rechargement qui le confirme : la carte « Comme
   * hier ? » disparaît aussitôt, et entriesRef suit la même liste (« Modifier » fonctionne sur la nouvelle nuit).
   */
  const mergeEntry = (saved: SleepEntry) => setEntries((state) => {
    if (state.status !== 'ready') return state
    const list = [saved, ...state.list.filter((e) => e.id !== saved.id)].sort((a, b) => b.date.localeCompare(a.date))
    entriesRef.current = list
    return { status: 'ready', list }
  })

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (savingRef.current) return
    const missing = missingFields(form, (key) => i18n.t(key))
    if (missing) {
      setStatus(null)
      setErrors(missing)
      setFocusErrors((n) => n + 1)
      return
    }
    savingRef.current = true
    setSaving(true)
    setStatus(null)
    try {
      const request = toRequest(form)
      const saved = form.id === null ? await createSleepEntry(request) : await updateSleepEntry(form.id, request)
      mergeEntry(saved)
      const updated = form.id !== null
      setErrors(noErrors)
      setPrefilledFrom(null)
      // Date du jour relue au moment de la réponse : elle a pu changer pendant l'attente (retour sur l'onglet)
      setForm(emptyForm(todayRef.current ?? browserToday()))
      if (updated) navigate(appRoutes.tracking, { replace: true })
      setReload((n) => n + 1)
      if (!updated) history.setPage(1)
      announce(updated ? 'Night updated.' : 'Night saved.', false, 'form')
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) {
        // Nuit supprimée entre-temps (autre onglet, page Razor)
        setErrors(noErrors)
        navigate(appRoutes.tracking, { replace: true })
        setReload((n) => n + 1)
        announce('This night no longer exists.')
      } else {
        setErrors(errorsFrom(error, fieldOrder, 'The night was not saved. Check the fields marked below.', (key) => i18n.t(key)))
        setFocusErrors((n) => n + 1)
      }
    } finally {
      savingRef.current = false
      setSaving(false)
    }
  }

  // ---------- Saisie express (« comme hier ») ----------

  // « Ajuster avant d'enregistrer » remplace la carte « Comme hier ? » : le focus passe au rappel qui la remplace
  // (après un enregistrement express refusé, il va plutôt au champ en erreur)
  useEffect(() => {
    if (prefilledFrom === null || !focusPrefilledNote.current) return
    focusPrefilledNote.current = false
    prefilledNote.current?.focus()
  }, [prefilledFrom])

  /** « Ajuster avant d'enregistrer » : le formulaire reprend les valeurs de la veille, modifiables. */
  const prefillLikeYesterday = (previous: SleepEntry, date: string) => {
    if (savingRef.current) return
    setStatus(null)
    setErrors(noErrors)
    setForm(expressForm(previous, date))
    focusPrefilledNote.current = true
    setPrefilledFrom(previous.date)
  }

  /** « Repartir d'un formulaire vide » */
  const clearPrefill = () => {
    setErrors(noErrors)
    setForm(emptyForm(today ?? browserToday()))
    setPrefilledFrom(null)
    formEl.current?.querySelector<HTMLInputElement>('input[name="date"]')?.focus()
  }

  /**
   * « Enregistrer comme hier » : un clic, avec exactement les valeurs affichées sur la carte (POST /api/sleep-entries,
   * mêmes règles qu'une saisie normale). La carte n'est proposée que sur un formulaire vierge : aucun brouillon perdu.
   */
  const saveLikeYesterday = async (previous: SleepEntry, date: string) => {
    if (savingRef.current) return
    // Formulaire au moment du clic : s'il change pendant l'attente (saisie, « Modifier »), on ne le remplace pas
    const started = form
    const unchanged = () => formRef.current === started
    savingRef.current = true
    setSaving(true)
    setStatus(null)
    try {
      // Valeurs de la carte, à la même précision que « Ajuster avant d'enregistrer » (la seconde)
      const created = await createSleepEntry({
        date, bedtime: withSeconds(timeOf(previous.bedtime)), wakeTime: withSeconds(timeOf(previous.wakeTime)),
        sleepOnsetMinutes: previous.sleepOnsetMinutes, awakenings: previous.awakenings,
        qualityRating: previous.qualityRating, refreshmentRating: previous.refreshmentRating, notes: null,
      })
      // La carte disparaît tout de suite ; le rechargement des nuits confirme ensuite l'historique
      mergeEntry(created)
      if (unchanged()) {
        setErrors(noErrors)
        setForm(emptyForm(todayRef.current ?? date))
        // La carte disparaît avec le bouton qui avait le focus : le clavier repart du champ de date
        const active = document.activeElement
        if (!active || active === document.body || active.closest('[data-st-express]'))
          formEl.current?.querySelector<HTMLInputElement>('input[name="date"]')?.focus({ preventScroll: true })
      }
      setReload((n) => n + 1)
      history.setPage(1)
      announce("Night saved with yesterday's values.", false, 'form')
    } catch (error) {
      // Date déjà saisie (autre onglet) : l'historique est rechargé pour afficher la nuit et retirer la carte
      if (error instanceof ApiError && error.status === 409) setReload((n) => n + 1)
      const errors = errorsFrom(error, fieldOrder, 'The night was not saved. Check the fields marked below.', (key) => i18n.t(key))
      if (unchanged()) {
        // Refusée (date déjà saisie, date future) ou serveur injoignable : formulaire prérempli avec l'erreur
        setForm(expressForm(previous, date))
        setPrefilledFrom(previous.date)
        setErrors(errors)
        setFocusErrors((n) => n + 1)
      } else {
        // Formulaire modifié entre-temps : il est conservé, la raison du refus est annoncée en tête
        setStatus({ text: errors.fields.date ?? errors.form.at(-1) ?? i18n.t('The night was not saved. Check the fields marked below.'), error: true })
      }
    } finally {
      savingRef.current = false
      setSaving(false)
    }
  }

  // ---------- Suppression ----------

  const askDelete = (entry: SleepEntry) => {
    deleteReturnId.current = entry.id
    setPendingDelete(entry)
    dialog.current?.showModal()
  }

  const onDialogClose = () => {
    setPendingDelete(null)
    // Fermeture (Annuler, Échap) : le focus revient au bouton « Supprimer » de la nuit, si elle existe encore
    const id = deleteReturnId.current
    deleteReturnId.current = null
    const button = id === null ? null : document.querySelector<HTMLButtonElement>(`[data-st-delete="${id}"]`)
    ;(button ?? document.getElementById('st-history-title'))?.focus()
  }

  const confirmDelete = async () => {
    const entry = pendingDelete
    if (!entry) return
    try {
      await deleteSleepEntry(entry.id)
      announce('The night of {0} was deleted.', false, 'history', dayLong(entry.date))
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) announce('This night no longer exists.', false, 'history')
      else {
        dialog.current?.close()
        announce('The server could not be reached. Check your connection, then try again.', true, 'history')
        return
      }
    }
    deleteReturnId.current = null
    dialog.current?.close()
    if (form.id === entry.id) navigate(appRoutes.tracking, { replace: true })
    setReload((n) => n + 1)
  }

  // ---------- Rendu ----------

  const isEditing = form.id !== null
  const editedEntry = list.find((entry) => entry.id === form.id)
  const formMaxDate = editedEntry && (!today || editedEntry.date > today) ? editedEntry.date : today
  const latest = list.find((e) => e.totalScore !== null) ?? null
  const editedDate = isEditing && form.date ? dayLong(form.date) : null
  const hasErrors = errors.form.length > 0 || Object.keys(errors.fields).length > 0
  // Saisie express : proposée pour une nouvelle nuit, tant que la nuit du jour n'est pas enregistrée. Seulement avec
  // la date du jour de l'utilisateur lue sur le serveur (son fuseau) : celle du navigateur peut être celle d'une autre nuit.
  const expressDate = today
  const previousNight = expressDate === null ? null : list.find((e) => e.date === dayBefore(expressDate)) ?? null
  const showExpress = expressDate !== null && entries.status === 'ready' && !isEditing && prefilledFrom === null && !hasErrors
    && isPristine(form, expressDate) && !list.some((e) => e.date === expressDate)

  // Aide et message d'erreur reliés au champ (aria-describedby), comme la vue Razor
  const live = rangeErrors(form, t)
  const err = (field: Field) => errors.fields[field] ?? live[field]
  const previewBlocked = live.sleepOnsetMinutes ?? live.awakenings
  const invalid = (field: Field) => (err(field) ? true : undefined)
  const describedBy = (field: Field, errorId: string, helpId?: string) =>
    [helpId, err(field) ? errorId : null].filter(Boolean).join(' ') || undefined
  const errorText = (field: Field, id: string) => err(field) && <p className="st-error" id={id}>{err(field)}</p>

  return (
    <div className="container-xxl st-track">

      <header className="st-track__head">
        <div>
          <h1 className="st-track__title">{t('Sleep tracking')}</h1>
          <p className="st-track__sub">{t('One entry per night: your bedtime, your wake-up time and how you slept.')}</p>
        </div>
        <nav className="st-track__links" aria-label={t('Related pages')}>
          <a className="btn btn-st-ghost" href={appRoutes.habits} onClick={(e) => followLink(e, appRoutes.habits)}>
            <CalendarIcon />
            {t('Habits')}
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

      <div className="st-track__layout">

        {/* ===================== FORMULAIRE (saisie et modification) ===================== */}
        <section ref={formCard} className={`st-card st-sleep-form${isEditing ? ' is-editing' : ''}`} id="st-form-card"
                 aria-labelledby="st-form-title">
          <h2 className="st-card__title" id="st-form-title">
            {editedDate === null ? t('New entry') : t('Edit the night of {0}', editedDate)}
          </h2>

          {editedEntry?.recordedTimeZoneId && (
            <p className="st-help">{t('Time zone for this entry: {0}', editedEntry.recordedTimeZoneId)}</p>
          )}

          {hasErrors && (
            <div className="st-status st-status--error" role="alert" tabIndex={-1} data-st-form-error>
              {errors.form.map((message) => <p className="m-0" key={message}>{message}</p>)}
            </div>
          )}

          {/* ===================== SAISIE EXPRESS (« comme hier », #52) ===================== */}
          {prefilledFrom !== null && (
            <div ref={prefilledNote} className="st-express st-express--prefilled" tabIndex={-1}>
              <p className="st-express__text">
                {t('Prefilled with the values of the night of {0}, except the notes. Check them, then save.', dayLong(prefilledFrom))}
              </p>
              <a className="st-link" href={appRoutes.tracking} onClick={(e) => {
                // Nouvel onglet (Ctrl, Cmd, clic du milieu) : le navigateur s'en charge, ce formulaire reste intact
                if (e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return
                e.preventDefault()
                clearPrefill()
              }}>
                {t('Start from an empty form')}
              </a>
            </div>
          )}
          {showExpress && expressDate !== null && previousNight && (
            <Express previous={previousNight} date={expressDate} saving={saving}
                     onSave={() => void saveLikeYesterday(previousNight, expressDate)}
                     onAdjust={() => prefillLikeYesterday(previousNight, expressDate)} />
          )}
          {showExpress && !previousNight && list.length > 0 && (
            <p className="st-express st-express--empty">
              {t('No night is recorded for yesterday, so there are no values to reuse. Fill in the form below.')}
            </p>
          )}

          <form ref={formEl} noValidate onSubmit={(e) => void submit(e)}>
            <div className="st-field">
              <label className="form-label" htmlFor="st-date">{t('Date')}</label>
              <input className="form-control" type="date" id="st-date" name="date" required
                     value={form.date} max={formMaxDate ?? undefined} onChange={(e) => set('date', e.target.value)}
                     aria-invalid={invalid('date')} aria-describedby={describedBy('date', 'st-date-error')} />
              {errorText('date', 'st-date-error')}
            </div>

            <div className="st-fields">
              <div className="st-field">
                <label className="form-label" htmlFor="st-bedtime">{t('Bedtime')}</label>
                <input className="form-control" type="time" id="st-bedtime" name="bedtime" required
                       value={form.bedtime} step={form.bedtime.length > 5 ? 1 : undefined} onChange={(e) => set('bedtime', e.target.value)}
                       aria-invalid={invalid('bedtime')} aria-describedby={describedBy('bedtime', 'st-bedtime-error')} />
                {errorText('bedtime', 'st-bedtime-error')}
              </div>
              <div className="st-field">
                <label className="form-label" htmlFor="st-waketime">{t('Wake-up time')}</label>
                <input className="form-control" type="time" id="st-waketime" name="wakeTime" required
                       value={form.wakeTime} step={form.wakeTime.length > 5 ? 1 : undefined} onChange={(e) => set('wakeTime', e.target.value)}
                       aria-invalid={invalid('wakeTime')} aria-describedby={describedBy('wakeTime', 'st-waketime-error')} />
                {errorText('wakeTime', 'st-waketime-error')}
              </div>
              <div className="st-field">
                <label className="form-label" htmlFor="st-onset">{t('Time to fall asleep (min)')}</label>
                <input className="form-control" type="number" id="st-onset" name="sleepOnsetMinutes" required
                       min={0} max={sleepLimits.maxSleepOnsetMinutes} step={1} inputMode="numeric"
                       value={form.sleepOnsetMinutes} onChange={(e) => set('sleepOnsetMinutes', e.target.value)}
                       aria-invalid={invalid('sleepOnsetMinutes')} aria-describedby={describedBy('sleepOnsetMinutes', 'st-onset-error')} />
                {errorText('sleepOnsetMinutes', 'st-onset-error')}
              </div>
              <div className="st-field">
                <label className="form-label" htmlFor="st-awakenings">{t('Number of awakenings')}</label>
                <input className="form-control" type="number" id="st-awakenings" name="awakenings" required
                       min={0} max={sleepLimits.maxAwakenings} step={1} inputMode="numeric"
                       value={form.awakenings} onChange={(e) => set('awakenings', e.target.value)}
                       aria-invalid={invalid('awakenings')} aria-describedby={describedBy('awakenings', 'st-awakenings-error')} />
                {errorText('awakenings', 'st-awakenings-error')}
              </div>
            </div>

            {/* Aperçu calculé par le serveur (/api/sleep-entries/duration) */}
            <div className={`st-duration${previewLoading ? ' is-loading' : ''}`} aria-live="polite" aria-atomic="true">
              <DurationPreview preview={bedtime && wakeTime && !previewBlocked ? preview : null} blocked={previewBlocked} />
            </div>

            <Rating id="quality" name="qualityRating" legend={t('Sleep quality')} value={form.qualityRating}
                    onChange={(v) => set('qualityRating', v)} low={t('1 · very poor')} high={t('10 · excellent')}
                    error={err('qualityRating')} />
            <Rating id="refresh" name="refreshmentRating" legend={t('Feeling on waking')} value={form.refreshmentRating}
                    onChange={(v) => set('refreshmentRating', v)} low={t('1 · not rested at all')} high={t('10 · very rested')}
                    error={err('refreshmentRating')} />

            <div className="st-field">
              <label className="form-label" htmlFor="st-notes">
                {t('Notes')} <span className="st-optional">{t('(optional)')}</span>
              </label>
              <textarea className="form-control" id="st-notes" name="notes" rows={3} maxLength={sleepLimits.maxNotesLength}
                        value={form.notes} onChange={(e) => set('notes', e.target.value)}
                        aria-invalid={invalid('notes')} aria-describedby={describedBy('notes', 'st-notes-error')} />
              {errorText('notes', 'st-notes-error')}
            </div>

            <div className="st-form-actions">
              <button type="submit" className="btn btn-st" disabled={saving} aria-disabled={saving || undefined}>
                {saving ? t('Saving…') : isEditing ? t('Save changes') : t('Save this night')}
              </button>
              {isEditing && (
                <a className="btn btn-st-ghost" href={appRoutes.tracking}
                   onClick={(e) => followLink(e, appRoutes.tracking)}>
                  {t('Cancel')}
                </a>
              )}
            </div>
            <p className="st-save-feedback" role="status" aria-live="polite" aria-atomic="true">
              {status?.placement === 'form' ? status.text : ''}
            </p>
          </form>
        </section>

        <div className="st-track__side">

          {/* ===================== DERNIER SCORE ===================== */}
          {latest && (
            <section className="st-card st-last-score" aria-labelledby="st-score-title">
              <h2 className="st-card__title" id="st-score-title">{t('Latest score')}</h2>
              <div className="st-last-score__body">
                <p className="st-last-score__value">{latest.totalScore}<small>/100</small></p>
                <div className="st-last-score__text">
                  <p className="st-card__note">
                    {t('Night of {0}.', dayLong(latest.date))} {t('Informational score, not a medical diagnosis.')}
                  </p>
                  <a className="st-link" href={appRoutes.dashboard} onClick={(e) => followLink(e, appRoutes.dashboard)}>
                    {t('View my trends')}
                  </a>
                </div>
              </div>
            </section>
          )}

          {/* ===================== HISTORIQUE ===================== */}
          <section className="st-card st-history" aria-labelledby="st-history-title">
            <div className="st-card__head">
              <h2 className="st-card__title" id="st-history-title" tabIndex={-1}>{t('History')}</h2>
              {list.length > 0 && (
                <span className="st-chip">{list.length === 1 ? t('{0} night', 1) : t('{0} nights', list.length)}</span>
              )}
            </div>

            <p className={`st-save-feedback st-save-feedback--deletion${status?.placement === 'history' && status.error ? ' st-save-feedback--error' : ''}`}
               role="status" aria-live="polite" aria-atomic="true">
              {status?.placement === 'history' ? status.text : ''}
            </p>

            <Pagination page={history.page} pageCount={history.pageCount} setPage={history.setPage} />

            {entries.status === 'loading' && <p className="st-track__state" role="status">{t('Loading your nights…')}</p>}
            {entries.status === 'error' && (
              <div className="st-track__state st-track__state--error" role="alert">
                <p>{t('Your nights could not be loaded. Check your connection, then try again.')}</p>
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
                       strokeLinecap="round" strokeLinejoin="round"><path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" /></svg>
                </span>
                <p className="st-empty__title">{t('Log your first night')}</p>
                <p className="st-empty__text">
                  {t('Fill in the form to record last night. Your history and your Sleep Score will then appear here.')}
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
        <h2 className="st-dialog__title" id="st-delete-title">{t('Delete this night?')}</h2>
        <p className="st-dialog__text" id="st-delete-text">
          {pendingDelete && t('The night of {0} will be permanently deleted.', dayLong(pendingDelete.date))}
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

/** Aperçu « Durée réelle » (Views/Tracking/_Duration.cshtml). */
function DurationPreview({ preview, blocked }: { preview: Preview; blocked?: string }) {
  const { t, duration } = useI18n()
  const label = preview && preview.duration.actualSleepMinutes > 0 && preview.estimate
    ? t('Estimated sleep time')
    : t('Actual sleep time')
  if (!preview) {
    return (
      <>
        <p className="st-duration__label">{label}</p>
        <p className="st-duration__hint">{blocked ?? t('Enter your bedtime and wake-up time to see your actual sleep time.')}</p>
      </>
    )
  }
  const d = preview.duration
  if (d.actualSleepMinutes <= 0) {
    return (
      <>
        <p className="st-duration__label">{label}</p>
        <p className="st-duration__hint">
          {t('These values leave no sleep time. Check your bedtime, wake-up time, time to fall asleep and awakenings.')}
        </p>
      </>
    )
  }
  const target = duration(d.targetMinutes)
  return (
    <>
      <p className="st-duration__label">{label}</p>
      <p className="st-duration__value">{duration(d.actualSleepMinutes)}</p>
      <p className="st-duration__detail">
        {t('{0} in bed − {1} min to fall asleep − awakenings: {2} × {3} min',
          duration(d.timeInBedMinutes), d.sleepOnsetMinutes, d.awakenings, d.minutesPerAwakening)}
      </p>
      <p className="st-duration__gap">
        {d.gapMinutes < 0
          ? t('{0} below your goal of {1}', duration(d.gapMinutes), target)
          : d.gapMinutes > 0
            ? t('{0} above your goal of {1}', duration(d.gapMinutes), target)
            : t('Right on your goal of {0}', target)}
      </p>
    </>
  )
}

/** Carte « Comme hier ? » : valeurs de la veille, enregistrement en un clic ou préremplissage du formulaire. */
function Express({ previous, date, saving, onSave, onAdjust }: {
  previous: SleepEntry
  date: string
  saving: boolean
  onSave: () => void
  onAdjust: () => void
}) {
  const { t, dayLong } = useI18n()
  const clock = useClock()
  return (
    <section className="st-express" aria-labelledby="st-express-title" data-st-express>
      <h3 className="st-express__title" id="st-express-title">{t('Same as yesterday?')}</h3>
      <p className="st-express__text">{t('Reuse the values of the night of {0} for the night of {1}.', dayLong(previous.date), dayLong(date))}</p>
      <dl className="st-express__values">
        <div><dt>{t('Bedtime')}</dt><dd>{clock(previous.bedtime, true)}</dd></div>
        <div><dt>{t('Wake-up time')}</dt><dd>{clock(previous.wakeTime, true)}</dd></div>
        <div><dt>{t('Time to fall asleep')}</dt><dd>{t('{0} min', previous.sleepOnsetMinutes)}</dd></div>
        <div><dt>{t('Awakenings')}</dt><dd>{previous.awakenings === 0 ? t('None') : previous.awakenings}</dd></div>
        <div><dt>{t('Quality')}</dt><dd>{previous.qualityRating}<small>/10</small></dd></div>
        <div><dt>{t('Feeling on waking')}</dt><dd>{previous.refreshmentRating}<small>/10</small></dd></div>
      </dl>
      <div className="st-express__actions">
        <button type="button" className="btn btn-st" disabled={saving} aria-disabled={saving || undefined} onClick={onSave}>
          {saving ? t('Saving…') : t('Save like yesterday')}
        </button>
        <button type="button" className="btn btn-st-ghost" disabled={saving} onClick={onAdjust}>
          {t('Adjust before saving')}
        </button>
      </div>
    </section>
  )
}

/**
 * Heure courte de la langue, comme ToString("t") dans la vue Razor (fr « 07:05 », en « 7:05 AM », es « 7:05 »).
 * withSeconds : secondes affichées quand elles ne sont pas nulles (carte « Comme hier ? », comme ToString("T")).
 */
function useClock() {
  const { lang } = useI18n()
  const time = useMemo(() => new Intl.DateTimeFormat(lang, { hour: lang === 'fr' ? '2-digit' : 'numeric', minute: '2-digit' }), [lang])
  const timeSeconds = useMemo(() => new Intl.DateTimeFormat(lang,
    { hour: lang === 'fr' ? '2-digit' : 'numeric', minute: '2-digit', second: '2-digit' }), [lang])
  return (value: string, withSeconds = false) => {
    const [h, m, s] = value.split(':').map(Number)
    return (withSeconds && s ? timeSeconds : time).format(new Date(2000, 0, 1, h, m, s || 0))
  }
}

/** Une nuit de l'historique. */
function Entry({ entry, editing, onEdit, onDelete }: {
  entry: SleepEntry
  editing: boolean
  onEdit: () => void
  onDelete: () => void
}) {
  const { t, duration, dayLong } = useI18n()
  const wakeDate = localDate(entry.displayWakeTime, entry.date)
  const bedtimeDate = localDate(entry.displayBedtime, wakeDate)
  const night = dayLong(wakeDate)
  const clock = useClock()
  const bedtime = clock(localTime(entry.displayBedtime, entry.bedtime))
  const wakeTime = clock(localTime(entry.displayWakeTime, entry.wakeTime))
  const editUrl = appRoutes.editNight(entry.id)
  return (
    <li className={`st-entry${editing ? ' is-editing' : ''}`}>
      <div className="st-entry__head">
        <div>
          <h3 className="st-entry__date">{night}</h3>
          <p className="st-entry__times">{t('Bedtime {0} · Wake-up {1}', bedtimeDate === wakeDate ? bedtime : dayLong(bedtimeDate) + ' · ' + bedtime, wakeTime)}</p>
        </div>
        <div className="st-entry__actions">
          <a className="btn st-entry__btn" href={editUrl} aria-label={t('Edit the night of {0}', night)}
             onClick={(e) => { followLink(e, editUrl); if (e.defaultPrevented) onEdit() }}>
            <EditIcon />
            {t('Edit')}
          </a>
          <button type="button" className="btn st-entry__btn st-entry__btn--danger" data-st-delete={entry.id}
                  aria-label={t('Delete the night of {0}', night)} onClick={onDelete}>
            <TrashIcon />
            {t('Delete')}
          </button>
        </div>
      </div>
      <dl className="st-entry__stats">
        <div>
          <dt>{t('Night score')}</dt>
          <dd>
            {entry.totalScore !== null
              ? <>{entry.totalScore}<small>/100</small></>
              : <span className="st-entry__pending">{t('Not calculated yet')}</span>}
          </dd>
        </div>
        <div><dt>{t('Actual sleep time')}</dt><dd>{duration(entry.actualSleepMinutes)}</dd></div>
        <div><dt>{t('Quality')}</dt><dd>{entry.qualityRating}<small>/10</small></dd></div>
        <div><dt>{t('Feeling on waking')}</dt><dd>{entry.refreshmentRating}<small>/10</small></dd></div>
        <div><dt>{t('Awakenings')}</dt><dd>{entry.awakenings === 0 ? t('None') : entry.awakenings}</dd></div>
      </dl>
      {entry.notes && <p className="st-entry__notes">{entry.notes}</p>}
    </li>
  )
}
