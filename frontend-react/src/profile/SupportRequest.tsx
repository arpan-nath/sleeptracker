// src/profile/SupportRequest.tsx — fil d'une demande d'assistance (issue #109), comme Manage/SupportRequest.cshtml :
// messages du plus ancien au plus récent, réponse en bas, « Marquer comme résolue ». Une demande résolue reste lisible.
// Ouvrir le fil vaut lecture (le serveur baisse le compteur) ; une réponse du support arrivée pendant la lecture est
// annoncée, sans recharger d'office.
import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { getMySupportRequest, maxSupportMessage, replyToMySupportRequest, resolveMySupportRequest, type SupportThread } from '../api/support'
import { CharacterCount } from '../forms/CharacterCount'
import { counterId } from '../forms/formUtils'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink, supportRequestIdOf, useLocation } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { refreshSupportUnread, useSupportUpdates } from '../shell/supportUnread'
import AccountNav from './AccountNav'
import { useProfileStyles } from './common'
import { chipClass, localDateTime, reportRange, statusKey, topicKey, useSupportStyles } from './supportCommon'

export default function SupportRequest() {
  useProfileStyles()
  useSupportStyles()
  const { t, lang } = useI18n()
  const { pathname, search } = useLocation()
  const id = supportRequestIdOf(pathname)!
  const [thread, setThread] = useState<SupportThread | null>(null)
  const [loadError, setLoadError] = useState<'missing' | 'network' | null>(null)
  const [status, setStatus] = useState<MessageKey | null>(new URLSearchParams(search).get('created') ? 'Your request has been sent. The support team will reply here.' : null)
  const [replied, setReplied] = useState(false)
  const [body, setBody] = useState('')
  const [bodyError, setBodyError] = useState<string | null>(null)
  const [formError, setFormError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const latest = useRef<HTMLLIElement>(null)
  const focusLatest = useRef(new URLSearchParams(search).has('created'))

  const [reload, setReload] = useState(0)
  const load = useCallback(() => setReload((n) => n + 1), [])
  useEffect(() => {
    let active = true
    getMySupportRequest(id)
      .then((result) => {
        if (!active) return
        setThread(result)
        setLoadError(null)
        refreshSupportUnread()
      })
      .catch((error: unknown) => { if (active) setLoadError(error instanceof ApiError && error.status === 404 ? 'missing' : 'network') })
    return () => { active = false }
  }, [id, reload])
  useEffect(() => {
    if (thread && focusLatest.current) {
      focusLatest.current = false
      latest.current?.focus()
    }
  }, [thread])
  // Fil ouvert : une nouvelle réponse est annoncée (sans recharger d'office) ; une résolution recharge le fil
  useSupportUpdates(useCallback((update) => {
    if (update.requestId !== id) return
    if (update.reason === 'reply') setReplied(true)
    else if (update.reason === 'resolved') { setStatus('The request is marked as resolved.'); load() }
  }, [id, load]))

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
      await replyToMySupportRequest(id, body)
      setBody('')
      setStatus('Your message has been sent.')
      focusLatest.current = true
      load()
    } catch (error) {
      if (error instanceof ApiError && error.status === 422) {
        setBodyError(error.fieldErrors.body?.[0] ?? null)
        setFormError(t('Your message was not sent. Check the highlighted field.'))
      } else if (error instanceof ApiError && error.status === 409) {
        // Résolue entre-temps : le texte tapé reste dans le champ pour pouvoir le copier dans une nouvelle demande
        setFormError(error.message)
      } else {
        setFormError(t('The server could not be reached. Check your connection, then try again.'))
      }
    } finally { setBusy(false) }
  }

  const resolve = async () => {
    if (busy) return
    setBusy(true); setFormError(null)
    try {
      await resolveMySupportRequest(id)
      setStatus('The request is marked as resolved.')
      load()
    } catch {
      setFormError(t('The server could not be reached. Check your connection, then try again.'))
    } finally { setBusy(false) }
  }

  const back = appRoutes.accountSupport
  const newUrl = appRoutes.newSupportRequest()
  const resolved = thread?.status === 'Resolved'

  return (
    <div className="container-xxl st-account">
      <header className="st-account__head">
        <h1 className="st-account__title">{t('My account')}</h1>
        <p className="st-account__sub">{t('Your profile, your password and your personal data.')}</p>
      </header>
      <div className="row g-4">
        <AccountNav current="support" />
        <div className="col-12 col-lg-9 col-xl-7 st-auth st-account__panel">
          <p className="st-support__back"><a href={back} onClick={(e) => followLink(e, back)}>{t('Back to my requests')}</a></p>
          <DelayedLoading active={!thread && !loadError} className="st-support__meta" />
          {loadError && (
            <div className="st-status st-status--error" role="alert">
              <p>{t(loadError === 'missing' ? 'This request was not found.' : 'The server could not be reached. Check your connection, then try again.')}</p>
              {loadError === 'network' && <button className="btn btn-st-ghost" type="button" onClick={() => { load() }}>{t('Try again')}</button>}
            </div>
          )}
          {thread && (
            <section className="st-account__card st-support" aria-labelledby="st-thread-title">
              <header className="st-thread__head">
                <div className="st-support__row">
                  <h2 className="st-account__card-title mb-0" id="st-thread-title">{t(topicKey(thread.topic))}</h2>
                  <span className={`st-chip ${chipClass(thread.status)}`}>
                    <span className="visually-hidden">{t('Status')}: </span><span className="st-chip__dot" aria-hidden="true" />{t(statusKey(thread.status, false))}
                  </span>
                </div>
                <p className="st-support__meta mb-0">{t('Request no. {0}', thread.id)} · {t('Opened {0}', localDateTime(lang, thread.createdAt))}</p>
                {thread.reportId !== null && (
                  <p className="st-thread__report mb-0">
                    {t('Related report:')}{' '}
                    {thread.report
                      ? <a href={`${appRoutes.reports}?id=${thread.report.id}`} onClick={(e) => followLink(e, `${appRoutes.reports}?id=${thread.report!.id}`)}>{reportRange(lang, thread.report.start, thread.report.end)}</a>
                      : <span className="st-support__muted">{t('Report deleted')}</span>}
                  </p>
                )}
              </header>

              <div role="status">
                {status && <p className="st-status">{t(status)}</p>}
                {replied && (
                  <p className="st-status">
                    {t('The support team has replied.')}{' '}
                    <button type="button" className="btn btn-link p-0 align-baseline" onClick={() => { setReplied(false); focusLatest.current = true; load() }}>{t('Show the reply')}</button>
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
                        <strong>{message.fromSupport ? t('SleepTrack team') : t('You')}</strong>
                        <time dateTime={message.createdAt}>{localDateTime(lang, message.createdAt)}</time>
                      </p>
                      <div className="st-thread__body">{message.body}</div>
                    </li>
                  )
                })}
              </ol>

              {resolved ? (
                <div className="st-thread__closed">
                  <p className="mb-0">{t('This request is resolved. You can still read it; to ask something else, open a new request.')}</p>
                  <a className="btn btn-st-ghost" href={newUrl} onClick={(e) => followLink(e, newUrl)}>{t('Open a new request')}</a>
                </div>
              ) : (
                <>
                  <form className="st-thread__reply" noValidate onSubmit={(e) => { void reply(e) }}>
                    {formError && <p className="st-status st-status--error" role="alert">{formError}</p>}
                    <div className="st-field">
                      <label className="form-label" htmlFor="st-reply-body">{t('Your reply')}</label>
                      <textarea className="form-control st-support__textarea" id="st-reply-body" rows={5} maxLength={maxSupportMessage} required
                                value={body} disabled={busy} aria-invalid={bodyError ? true : undefined}
                                aria-describedby={['st-reply-help', bodyError ? 'st-reply-error' : '', counterId('st-reply-body')].filter(Boolean).join(' ')}
                                onChange={(e) => setBody(e.target.value)} />
                      <p className="st-support__help" id="st-reply-help">{t('Up to 2000 characters. Do not include your password.')}</p>
                      {bodyError && <p className="st-error" id="st-reply-error">{bodyError}</p>}
                      <CharacterCount fieldId="st-reply-body" length={body.length} max={maxSupportMessage} />
                    </div>
                    <div className="st-account__actions">
                      <button type="submit" className="btn btn-st" disabled={busy}>{t('Send')}</button>
                    </div>
                  </form>
                  <div className="st-thread__resolve">
                    <p className="st-support__help mb-0">{t('Problem solved? Close the request; it stays in your history.')}</p>
                    <button type="button" className="btn btn-st-ghost" disabled={busy} onClick={() => { void resolve() }}>{t('Mark as resolved')}</button>
                  </div>
                </>
              )}
            </section>
          )}
          {loadError === 'missing' && <a className="btn btn-st-ghost" href={back} onClick={(e) => followLink(e, back)}>{t('Back to my requests')}</a>}
        </div>
      </div>
    </div>
  )
}
