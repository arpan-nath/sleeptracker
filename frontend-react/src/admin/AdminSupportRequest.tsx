// src/admin/AdminSupportRequest.tsx — fil d'une demande vu par le support (issue #109), comme
// Views/AdminSupport/Details.cshtml : réponse signée « Équipe SleepTrack » côté utilisateur, courriel du membre ici.
import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { getSupportRequest, maxSupportMessage, replyToSupportRequest, resolveSupportRequest, type SupportThread } from '../api/support'
import { CharacterCount } from '../forms/CharacterCount'
import { counterId } from '../forms/formUtils'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { chipClass, reportRange, statusKey, topicKey, useSupportStyles, utcDateTime } from '../profile/supportCommon'
import { adminSupportRequestIdOf, appRoutes, followLink, useLocation } from '../router'
import { refreshSupportOpen, useSupportQueueUpdates } from '../shell/supportQueue'
import { DelayedLoading } from './adminLoading'

/** Retour vers la liste : seulement une adresse de la file du support (pas de destination arbitraire). */
function returnTo(search: string): string {
  const value = new URLSearchParams(search).get('returnTo') ?? ''
  return value.startsWith(appRoutes.adminSupport()) && !value.includes('//') ? value : appRoutes.adminSupport()
}

export default function AdminSupportRequest() {
  useSupportStyles()
  const { t, lang } = useI18n()
  const { pathname, search } = useLocation()
  const id = adminSupportRequestIdOf(pathname)!
  const back = returnTo(search)
  const [data, setData] = useState<{ thread: SupportThread; self: boolean } | null>(null)
  const [loadError, setLoadError] = useState<'missing' | 'forbidden' | 'network' | null>(null)
  const [status, setStatus] = useState<MessageKey | null>(null)
  const [body, setBody] = useState('')
  const [bodyError, setBodyError] = useState<string | null>(null)
  const [formError, setFormError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const latest = useRef<HTMLLIElement>(null)
  const focusLatest = useRef(false)
  const [replied, setReplied] = useState<'reply' | 'answered' | null>(null)

  const [reload, setReload] = useState(0)
  const load = useCallback(() => setReload((n) => n + 1), [])
  useEffect(() => {
    let active = true
    getSupportRequest(id)
      .then((result) => {
        if (!active) return
        setData(result)
        setLoadError(null)
      })
      .catch((error: unknown) => {
        if (!active) return
        setLoadError(error instanceof ApiError && error.status === 404 ? 'missing' : error instanceof ApiError && error.status === 403 ? 'forbidden' : 'network')
      })
    return () => { active = false }
  }, [id, reload])
  // Fil ouvert : une réponse de l'utilisateur ou d'un autre membre est annoncée (sans recharger d'office, la réponse en
  // cours de saisie reste) ; une résolution recharge le fil
  useSupportQueueUpdates(useCallback((update) => {
    if (update.requestId !== id) return
    if (update.reason === 'reply' || update.reason === 'answered') setReplied(update.reason)
    else if (update.reason === 'resolved') { setReplied(null); setStatus('The request is marked as resolved.'); load() }
  }, [id, load]))
  useEffect(() => {
    if (data && focusLatest.current) {
      focusLatest.current = false
      latest.current?.focus()
    }
  }, [data])

  const reply = async (event: FormEvent) => {
    event.preventDefault()
    if (busy) return
    if (!body.trim() || body.trim().length > maxSupportMessage) {
      setBodyError(t('Write a message of 1 to 2000 characters.'))
      setFormError(t('Your message was not sent. Check the highlighted field.'))
      return
    }
    setBusy(true); setBodyError(null); setFormError(null); setStatus(null)
    try {
      await replyToSupportRequest(id, body)
      setBody('')
      setStatus('Your reply has been sent. The user is notified in SleepTrack.')
      setReplied(null)
      focusLatest.current = true
      load()
      refreshSupportOpen()
    } catch (error) {
      if (error instanceof ApiError && error.status === 422) {
        setBodyError(error.fieldErrors.body?.[0] ?? null)
        setFormError(t('Your message was not sent. Check the highlighted field.'))
      } else if (error instanceof ApiError && error.status === 409) {
        setFormError(error.message)
        load()
      } else {
        setFormError(t('The server could not be reached. Check your connection, then try again.'))
      }
    } finally { setBusy(false) }
  }

  const resolve = async () => {
    if (busy) return
    setBusy(true); setFormError(null)
    try {
      await resolveSupportRequest(id)
      setStatus('The request is marked as resolved.')
      setReplied(null)
      load()
      refreshSupportOpen()
    } catch {
      setFormError(t('The server could not be reached. Check your connection, then try again.'))
    } finally { setBusy(false) }
  }

  const thread = data?.thread
  return (
    <div className="st-support">
      <header className="st-admin__head">
        <h1 className="st-admin__title">{thread ? t('Request no. {0}', thread.id) : t('Support')}</h1>
        {thread && <p className="st-admin__intro">{thread.email}</p>}
      </header>
      <DelayedLoading active={!data && !loadError} />
      {loadError && (
        <div className="st-status st-status--error" role="alert">
          <p>{t(loadError === 'missing' ? 'This request was not found.' : loadError === 'forbidden' ? 'Access denied' : 'The server could not be reached. Check your connection, then try again.')}</p>
          {loadError === 'network' && <button className="btn btn-st-ghost" type="button" onClick={() => { load() }}>{t('Try again')}</button>}
        </div>
      )}
      {thread && (
        <section className="st-admin__card st-support__card" aria-labelledby="st-thread-title">
          <header className="st-thread__head">
            <div className="st-support__row">
              <h2 className="st-thread__title" id="st-thread-title">{t(topicKey(thread.topic))}</h2>
              <span className={`st-chip ${chipClass(thread.status)}`}>
                <span className="visually-hidden">{t('Status')}: </span><span className="st-chip__dot" aria-hidden="true" />{t(statusKey(thread.status, true))}
              </span>
            </div>
            <p className="st-support__meta mb-0">{t('Opened {0}', `${utcDateTime(lang, thread.createdAt)} ${t('UTC')}`)}</p>
            {thread.reportId !== null && (
              <p className="st-thread__report mb-0">
                {t('Related report:')}{' '}
                {thread.report
                  ? <span>{t('Report no. {0}', thread.report.id)} · {reportRange(lang, thread.report.start, thread.report.end)}</span>
                  : <span className="st-support__muted">{t('Report no. {0}', thread.reportId)} · {t('Report deleted')}</span>}
              </p>
            )}
          </header>

          <div role="status">
            {status && <p className="st-status">{t(status)}</p>}
            {replied && (
              <p className="st-status">
                {t(replied === 'reply' ? 'The user has replied.' : 'Another support member has replied.')}{' '}
                <button type="button" className="btn btn-link p-0 align-baseline" onClick={() => { setReplied(null); focusLatest.current = true; load() }}>{t('Show the reply')}</button>
              </p>
            )}
          </div>

          <ol className="st-thread" aria-label={t('Messages')}>
            {thread.messages.map((message, index) => {
              const last = index === thread.messages.length - 1
              return (
                <li key={message.id} className={`st-thread__msg${message.fromSupport ? ' st-thread__msg--support' : ''}`}
                    ref={last ? latest : undefined} tabIndex={last ? -1 : undefined}>
                  <p className="st-thread__author">
                    <strong>{message.fromSupport ? t('SleepTrack team') : thread.email}</strong>
                    {message.fromSupport && <span className="st-support__muted">{message.staffEmail ?? t('Former support member')}</span>}
                    <time dateTime={message.createdAt}>{utcDateTime(lang, message.createdAt)} {t('UTC')}</time>
                  </p>
                  <div className="st-thread__body">{message.body}</div>
                </li>
              )
            })}
          </ol>

          {thread.status === 'Resolved' ? (
            <p className="st-thread__closed mb-0">{t('This request is resolved. The conversation is read-only.')}</p>
          ) : data.self ? (
            <p className="st-thread__closed mb-0">{t('This is your own request: another support member must answer it.')}</p>
          ) : (
            <>
              <form className="st-thread__reply" noValidate onSubmit={(e) => { void reply(e) }}>
                {formError && <p className="st-status st-status--error" role="alert">{formError}</p>}
                <label className="form-label" htmlFor="st-reply-body">{t('Your reply')}</label>
                <textarea className="form-control st-support__textarea" id="st-reply-body" rows={5} maxLength={maxSupportMessage} required
                          value={body} disabled={busy} aria-invalid={bodyError ? true : undefined}
                          aria-describedby={['st-reply-help', bodyError ? 'st-reply-error' : '', counterId('st-reply-body')].filter(Boolean).join(' ')}
                          onChange={(e) => setBody(e.target.value)} />
                <p className="st-support__help" id="st-reply-help">{t('Up to 2000 characters. The user sees it signed “SleepTrack team”.')}</p>
                {bodyError && <p className="st-error" id="st-reply-error">{bodyError}</p>}
                <CharacterCount fieldId="st-reply-body" length={body.length} max={maxSupportMessage} />
                <div className="st-thread__actions">
                  <button type="submit" className="btn btn-st" disabled={busy}>{t('Send reply')}</button>
                </div>
              </form>
              <div className="st-thread__resolve">
                <p className="st-support__help mb-0">{t('Problem solved? The user can still read the conversation but can no longer reply.')}</p>
                <button type="button" className="btn btn-st-ghost" disabled={busy} onClick={() => { void resolve() }}>{t('Mark as resolved')}</button>
              </div>
            </>
          )}
        </section>
      )}
      <a className="btn btn-st-ghost mt-3" href={back} onClick={(e) => followLink(e, back)}>{t('Back to requests')}</a>
    </div>
  )
}
