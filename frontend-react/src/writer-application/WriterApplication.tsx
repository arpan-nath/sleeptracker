import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { getWriterApplication, submitWriterApplication, type WriterApplicationPage } from '../api/writerApplications'
import { useI18n } from '../i18n/context'
import { useLocation } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { useWriterApplicationStyles } from './common'

function formatUtc(value: string, lang: string, ceilToMinute = false): string {
  const parsed = new Date(value)
  if (ceilToMinute) parsed.setTime(Math.ceil(parsed.getTime() / 60_000) * 60_000)
  return new Intl.DateTimeFormat(lang, { dateStyle: 'short', timeStyle: 'short', timeZone: 'UTC' }).format(parsed)
}

export default function WriterApplication() {
  useWriterApplicationStyles()
  const { t, lang } = useI18n()
  const { search } = useLocation()
  const uploadTooLarge = new URLSearchParams(search).get('uploadTooLarge') === 'true'
  const [page, setPage] = useState<WriterApplicationPage | null>(null)
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState(false)
  const [motivation, setMotivation] = useState('')
  const [cv, setCv] = useState<File | null>(null)
  const [fileInputKey, setFileInputKey] = useState(0)
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({})
  const [submitError, setSubmitError] = useState(false)
  const [submitting, setSubmitting] = useState(false)

  const load = useCallback(async () => {
    setLoading(true)
    setLoadError(false)
    try {
      setPage(await getWriterApplication())
    } catch {
      setLoadError(true)
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    let active = true
    getWriterApplication().then((result) => {
      if (active) setPage(result)
    }).catch(() => {
      if (active) setLoadError(true)
    }).finally(() => {
      if (active) setLoading(false)
    })
    return () => { active = false }
  }, [])

  const send = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (!page || submitting) return
    setFieldErrors({})
    setSubmitError(false)
    const errors: Record<string, string[]> = {}
    if (!motivation.trim() || motivation.trim().length > 5000) {
      errors.motivation = [t('Write a motivation of 1 to 5000 characters.')]
    }
    if (!cv) errors.cv = [t('Choose a valid, unencrypted PDF CV.')]
    else if (cv.size > page.maxCvSizeMb * 1024 * 1024) errors.cv = [t('The CV exceeds the allowed size.')]
    if (Object.keys(errors).length) {
      setFieldErrors(errors)
      setSubmitError(true)
      return
    }

    setSubmitting(true)
    try {
      await submitWriterApplication(motivation, cv!)
      setMotivation('')
      setCv(null)
      setFileInputKey((key) => key + 1)
      await load()
    } catch (error) {
      setSubmitError(true)
      if (error instanceof ApiError) {
        setFieldErrors(error.fieldErrors)
        if (error.status === 413 || error.status === 422) {
          setCv(null)
          setFileInputKey((key) => key + 1)
        }
      }
    } finally {
      setSubmitting(false)
    }
  }

  const errorFor = (field: string) => fieldErrors[field]?.[0]
  const invalid = (field: string) => errorFor(field) ? 'true' : undefined
  const showForm = page?.eligibility.blocker === null
  const showLimitNotice = page?.eligibility.blocker === 'LimitReached' && page.application?.status !== 'Rejected'

  return (
    <div className="container-xxl st-admin st-writer">
      <div className="row justify-content-center">
        <div className="col-12 col-lg-9">
          <header className="st-admin__head">
            <h1 className="st-admin__title">{t('Become a writer')}</h1>
            <p className="st-admin__intro">{t('Tell us why you would like to contribute and send your PDF CV for review.')}</p>
          </header>

          <DelayedLoading active={loading} text="Loading your application…" className="st-writer__help" />
          {loadError && <div className="st-writer__notice" role="alert"><p>{t('Your application could not be loaded. Check your connection, then try again.')}</p><button className="btn btn-st-ghost" type="button" onClick={() => { void load() }}>{t('Try again')}</button></div>}
          {uploadTooLarge && <p className="st-status st-status--error" role="alert">{t('The CV exceeds the allowed size.')}</p>}

          {page?.application && (
            <section className="st-writer__panel mb-4" aria-labelledby="st-writer-status">
              <h2 className="st-writer__heading" id="st-writer-status">{t('Your application')}</h2>
              <p><strong>{t(page.application.status)}</strong></p>
              <p>{t('Submitted on:')} <time dateTime={page.application.submittedAt}>{formatUtc(page.application.submittedAt, lang)} {t('UTC')}</time></p>
              {page.application.status === 'Pending' ? (
                <p>{t('Your application is awaiting review. Your CV is private.')}</p>
              ) : (
                <>
                  <p>{t('The decision has been recorded and your CV has been deleted.')}</p>
                  {page.application.status === 'Accepted' ? (
                    <p>{t('Your writer role has been granted. Sign in again to refresh your access.')}</p>
                  ) : (
                    <>
                      <h3 className="st-writer__heading">{t('Rejection reason')}</h3>
                      <p className="st-writer__text">{page.application.rejectionReason}</p>
                      {page.eligibility.blocker === 'LimitReached' && <p>{t('You have submitted {0} applications. The limit for this account is {1}, so you cannot submit a new one.', page.eligibility.count, page.eligibility.max)}</p>}
                      {page.eligibility.blocker === 'ReapplyTooSoon' && page.eligibility.reapplyAt && <p>{t('You can submit a new application from {0} UTC.', formatUtc(page.eligibility.reapplyAt, lang, true))}</p>}
                      {page.eligibility.blocker === null && <p>{t('You can submit a new application below.')}</p>}
                    </>
                  )}
                </>
              )}
            </section>
          )}

          {page?.isWriter && page.application === null && <p className="st-writer__panel">{t('You already have the writer role.')}</p>}
          {showLimitNotice && <p className="st-writer__panel">{t('You have submitted {0} applications. The limit for this account is {1}, so you cannot submit a new one.', page!.eligibility.count, page!.eligibility.max)}</p>}

          {showForm && page && (
            <>
              {submitError && <div className="st-writer__notice" role="alert"><p>{t('Your application was not sent. Check the fields and select your PDF again.')}</p></div>}
              <form className="st-writer__panel" onSubmit={(event) => { void send(event) }} noValidate>
                <div className="mb-4">
                  <label className="form-label" htmlFor="st-writer-motivation">{t('Motivation')}</label>
                  <textarea className="form-control" id="st-writer-motivation" rows={7} maxLength={5000} required value={motivation}
                    aria-invalid={invalid('motivation')} aria-describedby="st-writer-motivation-help st-writer-motivation-error"
                    onChange={(event) => { setMotivation(event.target.value); setFieldErrors((current) => ({ ...current, motivation: [] })); setSubmitError(false) }} />
                  <p className="st-writer__help" id="st-writer-motivation-help">{t('Explain your interest and relevant experience. Maximum 5000 characters.')}</p>
                  <span className="st-writer__error" id="st-writer-motivation-error">{errorFor('motivation')}</span>
                </div>
                <div className="mb-4">
                  <label className="form-label" htmlFor="st-writer-cv">{t('CV in PDF')}</label>
                  <input key={fileInputKey} className="form-control" id="st-writer-cv" type="file" accept=".pdf,application/pdf" required
                    aria-invalid={invalid('cv')} aria-describedby="st-writer-cv-help st-writer-cv-error"
                    onChange={(event) => { setCv(event.target.files?.[0] ?? null); setFieldErrors((current) => ({ ...current, cv: [] })); setSubmitError(false) }} />
                  <p className="st-writer__help" id="st-writer-cv-help">{t('PDF only, without a password. Maximum {0} MB.', page.maxCvSizeMb)}</p>
                  <span className="st-writer__error" id="st-writer-cv-error">{errorFor('cv')}</span>
                </div>
                <p className="st-writer__help">{t('Only user administrators and super administrators can access your CV. It is deleted after the decision.')}</p>
                {page.eligibility.count > 0 && <p className="st-writer__help">{t('Applications remaining for this account: {0}.', page.eligibility.remaining)}</p>}
                <button className="btn btn-st" type="submit" disabled={submitting}>{submitting ? t('Saving…') : t('Submit application')}</button>
              </form>
            </>
          )}
        </div>
      </div>
    </div>
  )
}
