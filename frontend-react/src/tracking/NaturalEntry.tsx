// src/tracking/NaturalEntry.tsx — « Décrivez votre nuit en une phrase » (#58), mêmes classes et textes que la vue Razor
// (Views/Tracking/Index.cshtml, .st-natural). La proposition préremplit le formulaire de Tracking.tsx ; rien n'est
// enregistré avant le clic sur « Enregistrer cette nuit ». Masqué sans fournisseur d'IA.
import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { getNaturalEntryStatus, parseNaturalEntry, type NaturalEntryDraft } from '../api/naturalEntry'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'

/** Libellés des champs du formulaire, dans l'ordre de la page (rappel « Champs à compléter »). */
const fieldLabels: Array<[keyof NaturalEntryDraft, MessageKey]> = [
  ['date', 'Date'],
  ['bedtime', 'Bedtime'],
  ['wakeTime', 'Wake-up time'],
  ['sleepOnsetMinutes', 'Time to fall asleep (min)'],
  ['awakenings', 'Number of awakenings'],
  ['qualityRating', 'Sleep quality'],
  ['refreshmentRating', 'Feeling on waking'],
]

/** Message de l'erreur, choisi par le client (codes stables) pour rester dans la langue de l'interface. */
function errorKey(error: unknown): MessageKey {
  if (error instanceof ApiError) {
    const code = error.codes.sentence?.[0]
    if (code === 'empty') return 'Write a sentence describing your night.'
    if (code === 'too_long') return 'Your sentence cannot exceed 300 characters.'
    if (code === 'nothing_found') return 'No value could be read from this sentence. Rephrase it or fill in the form directly.'
    if (error.status === 429) return 'Too many requests. Wait a few minutes, then try again.'
  }
  return 'The sentence could not be analyzed. Try again or fill in the form directly.'
}

export default function NaturalEntry({ proposal, onProposal }: {
  /** Dernière proposition appliquée au formulaire ; null après l'enregistrement ou en modification. */
  proposal: NaturalEntryDraft | null
  onProposal: (draft: NaturalEntryDraft | null) => void
}) {
  const { t } = useI18n()
  const [available, setAvailable] = useState(false)
  const [maxLength, setMaxLength] = useState(300)
  const [sentence, setSentence] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<MessageKey | null>(null)
  const input = useRef<HTMLTextAreaElement>(null)
  const notice = useRef<HTMLDivElement>(null)
  // Faux après le démontage (« Modifier » une nuit) : une réponse arrivée ensuite ne doit rien remplacer
  const mounted = useRef(true)
  useEffect(() => {
    mounted.current = true
    return () => { mounted.current = false }
  }, [])

  // Zone affichée seulement si l'analyse est possible (fournisseur d'IA ou démonstration)
  useEffect(() => {
    let current = true
    getNaturalEntryStatus()
      .then((status) => {
        if (!current) return
        setAvailable(status.available)
        setMaxLength(status.maxLength)
      })
      .catch(() => { /* zone masquée : le formulaire reste utilisable */ })
    return () => { current = false }
  }, [])

  // Nouvelle proposition : focus sur le rappel « proposition à vérifier » (lu par les lecteurs d'écran)
  useEffect(() => {
    if (proposal) notice.current?.focus()
  }, [proposal])

  if (!available) return null

  const fail = (key: MessageKey) => {
    setError(key)
    onProposal(null)
    window.setTimeout(() => input.current?.focus(), 0)
  }

  const submit = async (event?: FormEvent<HTMLFormElement>) => {
    event?.preventDefault()
    if (busy) return
    if (sentence.trim() === '') {
      fail('Write a sentence describing your night.')
      return
    }
    setBusy(true)
    setError(null)
    try {
      const draft = await parseNaturalEntry(sentence)
      if (mounted.current) onProposal(draft)
    } catch (err) {
      if (mounted.current) fail(errorKey(err))
    } finally {
      if (mounted.current) setBusy(false)
    }
  }

  // Entrée envoie la phrase ; Maj+Entrée garde un retour à la ligne
  const onKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key === 'Enter' && !event.shiftKey && !event.nativeEvent.isComposing) {
      event.preventDefault()
      void submit()
    }
  }

  const missing = proposal ? fieldLabels.filter(([field]) => proposal[field] === null).map(([, label]) => t(label)) : []

  return (
    <>
      <form className="st-natural" noValidate onSubmit={(e) => void submit(e)}>
        <label className="form-label" htmlFor="st-natural-sentence">
          {t('Describe your night in one sentence')} <span className="st-optional">{t('(optional)')}</span>
        </label>
        <textarea ref={input} className="form-control" id="st-natural-sentence" name="sentence" rows={3} maxLength={maxLength}
                  value={sentence} onKeyDown={onKeyDown}
                  onChange={(e) => { setSentence(e.target.value); setError(null) }}
                  aria-invalid={error ? true : undefined}
                  aria-describedby={error ? 'st-natural-help st-natural-error' : 'st-natural-help'} />
        <p className="st-help" id="st-natural-help">
          {t('Example: “In bed at 11:30 pm, up at 7 am, fell asleep in 20 min, woke up twice, quality 7, rested 6.”')}{' '}
          {t("Only this sentence and today's date are sent for analysis; your name and email are never added to it.")}
        </p>
        {error && <p className="st-error" id="st-natural-error">{t(error)}</p>}
        <div className="st-natural__actions">
          <button type="submit" className="btn btn-st-ghost" aria-disabled={busy || undefined}>
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
                 strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M17 6H3" /><path d="M21 12H3" /><path d="M15 18H3" /></svg>
            <span>{busy ? t('Reading your sentence…') : t('Fill in the form')}</span>
          </button>
        </div>
      </form>

      {proposal && (
        <div ref={notice} className="st-natural__notice" role="status" tabIndex={-1}>
          <p className="st-natural__notice-title">{t('Proposal to check')}</p>
          <p>{t('The form below has been pre-filled from your sentence. Check each value: nothing is saved until you select “Save this night”.')}</p>
          {missing.length > 0 && <p>{t('Fields to complete: {0}.', missing.join(', '))}</p>}
          {proposal.isDemo && <p className="st-natural__demo">{t('Demo proposal, without AI.')}</p>}
        </div>
      )}
    </>
  )
}
