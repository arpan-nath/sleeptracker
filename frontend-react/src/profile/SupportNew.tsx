// src/profile/SupportNew.tsx — nouvelle demande d'assistance (issue #109), comme Manage/SupportNew.cshtml : sujet,
// rapport concerné facultatif (prérempli depuis « Signaler un problème » sur un rapport) et message.
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { createSupportRequest, getSupportReports, maxSupportMessage, supportTopics, type SupportReport, type SupportTopic } from '../api/support'
import { CharacterCount } from '../forms/CharacterCount'
import { counterId } from '../forms/formUtils'
import { useI18n } from '../i18n/context'
import { appRoutes, followLink, navigate, useLocation } from '../router'
import AccountNav from './AccountNav'
import { useProfileStyles } from './common'
import { reportRange, topicKey, useSupportStyles } from './supportCommon'

type Field = 'topic' | 'reportId' | 'body'

export default function SupportNew() {
  useProfileStyles()
  useSupportStyles()
  const { t, lang } = useI18n()
  const { search } = useLocation()
  const requestedReport = Number(new URLSearchParams(search).get('reportId')) || null
  const [reports, setReports] = useState<SupportReport[]>([])
  const [topic, setTopic] = useState<SupportTopic | ''>('')
  const [reportId, setReportId] = useState<number | null>(null)
  const [body, setBody] = useState('')
  const [errors, setErrors] = useState<Partial<Record<Field, string>>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const alert = useRef<HTMLParagraphElement>(null)

  useEffect(() => {
    let active = true
    getSupportReports().then((list) => {
      if (!active) return
      setReports(list)
      // Depuis un rapport : sujet « Rapports » et rapport joint, seulement s'il appartient à l'utilisateur
      if (requestedReport && list.some((r) => r.id === requestedReport)) {
        setReportId(requestedReport)
        setTopic('Reports')
      }
    }).catch(() => { /* sans liste : la demande reste possible sans rapport */ })
    return () => { active = false }
  }, [requestedReport])

  useEffect(() => { if (formError) alert.current?.focus() }, [formError])

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (busy) return
    const local: Partial<Record<Field, string>> = {}
    if (!topic) local.topic = t('Choose a topic.')
    if (!body.trim() || body.trim().length > maxSupportMessage) local.body = t('Write a message of 1 to 2000 characters.')
    setErrors(local)
    if (Object.keys(local).length > 0) {
      setFormError(t('Your request was not sent. Check the highlighted fields.'))
      return
    }
    setBusy(true)
    setFormError(null)
    try {
      const { id } = await createSupportRequest(topic, body, reportId)
      navigate(`${appRoutes.supportRequest(id)}?created=true`)
    } catch (error) {
      if (error instanceof ApiError && error.status === 422) {
        setErrors({ topic: error.fieldErrors.topic?.[0], reportId: error.fieldErrors.reportId?.[0], body: error.fieldErrors.body?.[0] })
        setFormError(t('Your request was not sent. Check the highlighted fields.'))
      } else {
        setFormError(t('The server could not be reached. Check your connection, then try again.'))
      }
      setBusy(false)
    }
  }

  const describedBy = (field: Field, ...ids: string[]) => [...ids, errors[field] ? `st-${field}-error` : ''].filter(Boolean).join(' ') || undefined

  return (
    <div className="container-xxl st-account">
      <header className="st-account__head">
        <h1 className="st-account__title">{t('My account')}</h1>
        <p className="st-account__sub">{t('Your profile, your password and your personal data.')}</p>
      </header>
      <div className="row g-4">
        <AccountNav current="support" />
        <div className="col-12 col-lg-9 col-xl-7 st-auth st-account__panel">
          <section className="st-account__card st-support" aria-labelledby="st-support-new-title">
            <h2 className="st-account__card-title" id="st-support-new-title">{t('New request')}</h2>
            <p className="st-auth__text">{t('Describe the problem as precisely as you can. The support team replies in this conversation.')}</p>
            {formError && <p className="st-status st-status--error" role="alert" tabIndex={-1} ref={alert}>{formError}</p>}

            <form noValidate onSubmit={(e) => { void submit(e) }}>
              <div className="st-field">
                <label className="form-label" htmlFor="st-support-topic">{t('Topic')}</label>
                <select className="form-select" id="st-support-topic" value={topic} required disabled={busy}
                        aria-invalid={errors.topic ? true : undefined} aria-describedby={describedBy('topic')}
                        onChange={(e) => setTopic(e.target.value as SupportTopic | '')}>
                  <option value="">{t('Choose a topic')}</option>
                  {supportTopics.map((value) => <option key={value} value={value}>{t(topicKey(value))}</option>)}
                </select>
                {errors.topic && <p className="st-error" id="st-topic-error">{errors.topic}</p>}
              </div>

              {reports.length > 0 && (
                <div className="st-field">
                  <label className="form-label" htmlFor="st-support-report">{t('Related report (optional)')}</label>
                  <select className="form-select" id="st-support-report" value={reportId ?? ''} disabled={busy}
                          aria-invalid={errors.reportId ? true : undefined} aria-describedby={describedBy('reportId', 'st-report-help')}
                          onChange={(e) => setReportId(e.target.value ? Number(e.target.value) : null)}>
                    <option value="">{t('No report')}</option>
                    {reports.map((report) => <option key={report.id} value={report.id}>{t('Report {0}', reportRange(lang, report.start, report.end))}</option>)}
                  </select>
                  <p className="st-support__help" id="st-report-help">{t('The support team sees which report you mean.')}</p>
                  {errors.reportId && <p className="st-error" id="st-reportId-error">{errors.reportId}</p>}
                </div>
              )}

              <div className="st-field">
                <label className="form-label" htmlFor="st-support-body">{t('Your message')}</label>
                <textarea className="form-control st-support__textarea" id="st-support-body" rows={7} maxLength={maxSupportMessage} required
                          value={body} disabled={busy} aria-invalid={errors.body ? true : undefined}
                          aria-describedby={describedBy('body', 'st-body-help', counterId('st-support-body'))}
                          onChange={(e) => setBody(e.target.value)} />
                <p className="st-support__help" id="st-body-help">{t('Up to 2000 characters. Do not include your password.')}</p>
                {errors.body && <p className="st-error" id="st-body-error">{errors.body}</p>}
                <CharacterCount fieldId="st-support-body" length={body.length} max={maxSupportMessage} />
              </div>

              <div className="st-account__actions">
                <button type="submit" className="btn btn-st" disabled={busy}>{t('Send request')}</button>
                <a className="btn btn-st-ghost" href={appRoutes.accountSupport} onClick={(e) => followLink(e, appRoutes.accountSupport)}>{t('Cancel')}</a>
              </div>
            </form>
          </section>
        </div>
      </div>
    </div>
  )
}
