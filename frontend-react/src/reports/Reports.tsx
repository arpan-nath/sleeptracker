import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import {
  createReport, getReportPdf, getReportStatus, getReports, sendReportEmail, setWeeklySummary,
  type HabitLink, type ReportDetail, type ReportsPageResponse,
} from '../api/reports'
import Pagination from '../Pagination'
import { useI18n, type I18n } from '../i18n/context'
import { appRoutes, followLink, navigate, useLocation } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { deleteScreenCache, readScreenCache, writeScreenCache } from '../shell/screenCache'
import { usePagination } from '../usePagination'
import { useReportStyles } from './common'
import ReportChart from './ReportChart'
import { useReportLive } from './useReportLive'

type PageState = { status: 'loading' } | { status: 'error'; notFound?: boolean } | { status: 'ready'; data: ReportsPageResponse }
type RangeIssue = { message: string; field: 'start' | 'end' | null }
type DatedNotice = { search: string; text: string; error: boolean }

const componentMaxima = { duration: 40, quality: 30, routine: 30 } as const

const isoDay = (date: Date) => `${date.getUTCFullYear()}-${String(date.getUTCMonth() + 1).padStart(2, '0')}-${String(date.getUTCDate()).padStart(2, '0')}`
const addDays = (iso: string, amount: number) => {
  const date = new Date(`${iso}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + amount)
  return isoDay(date)
}
const daysBetween = (start: string, end: string) =>
  Math.round((new Date(`${end}T00:00:00Z`).getTime() - new Date(`${start}T00:00:00Z`).getTime()) / 86_400_000) + 1

function displayDate(iso: string, lang: I18n['lang'], options: Intl.DateTimeFormatOptions = { day: 'numeric', month: 'short', year: 'numeric' }) {
  return new Intl.DateTimeFormat(lang, { ...options, timeZone: 'UTC' }).format(new Date(`${iso}T00:00:00Z`))
}

function displayTimestamp(iso: string, lang: I18n['lang']) {
  const date = new Date(iso.endsWith('Z') ? iso : `${iso}Z`)
  return new Intl.DateTimeFormat(lang, { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' }).format(date)
}

function formatDecimal(value: number | null | undefined, lang: I18n['lang']): string {
  return value === null || value === undefined
    ? '—'
    : new Intl.NumberFormat(lang, { maximumFractionDigits: 1 }).format(value)
}

function errorMessage(error: unknown, fallback: string): string {
  return error instanceof ApiError && error.title ? error.title : fallback
}

function fieldErrors(error: ApiError, field: string): string | null {
  const value = Object.entries(error.fieldErrors).find(([key]) => key.toLowerCase() === field.toLowerCase())?.[1]
  return value?.[0] ?? null
}

function validateRange(start: string, end: string, today: string, maxRangeDays: number, i18n: I18n): RangeIssue | null {
  if (!start || !end) return { message: i18n.t('Choose a start date and an end date.'), field: !start ? 'start' : 'end' }
  if (end > today) return { message: i18n.t('The end date cannot be in the future.'), field: 'end' }
  const days = daysBetween(start, end)
  if (days < 1) return { message: i18n.t('The start date must be on or before the end date.'), field: 'start' }
  if (days > maxRangeDays) return { message: i18n.t('A report covers at most 90 days.'), field: 'start' }
  return null
}

export default function Reports() {
  useReportStyles()
  const i18n = useI18n()
  const { t, lang, number, nights } = i18n
  const location = useLocation()
  const cacheKey = `reports:${lang}:${location.search}`
  const initialCached = readScreenCache<ReportsPageResponse>(cacheKey)
  const [state, setState] = useState<PageState>(() => (initialCached ? { status: 'ready', data: initialCached } : { status: 'loading' }))
  const [reload, setReload] = useState(0)
  const [start, setStart] = useState(() => initialCached?.dateRangeStart ?? '')
  const [end, setEnd] = useState(() => initialCached?.dateRangeEnd ?? '')
  const [preset, setPreset] = useState<number | null>(null)
  const [submitBusy, setSubmitBusy] = useState(false)
  const [submitError, setSubmitError] = useState<{ search: string; text: string } | null>(null)
  const [serverDateErrors, setServerDateErrors] = useState<{ start: string | null; end: string | null }>({ start: null, end: null })
  const [notice, setNotice] = useState<DatedNotice | null>(null)
  const [emailBusy, setEmailBusy] = useState(false)
  const [weeklyBusy, setWeeklyBusy] = useState(false)
  const [weeklyNotice, setWeeklyNotice] = useState<DatedNotice | null>(null)
  const [weeklySubscribedOverride, setWeeklySubscribedOverride] = useState<{ search: string; value: boolean } | null>(null)
  const [completionNotice, setCompletionNotice] = useState<DatedNotice | null>(null)
  const periodRef = useRef<HTMLDivElement>(null)
  const maxQuickRange = state.status === 'ready' ? state.data.maxRangeDays : null

  const reloadPage = useCallback(() => setReload((value) => value + 1), [])

  useEffect(() => {
    let current = true
    getReports(location.search, lang)
      .then((data) => {
        writeScreenCache(cacheKey, data)
        if (!current) return
        setState({ status: 'ready', data })
        setSubmitBusy(false)
        setStart(data.dateRangeStart)
        setEnd(data.dateRangeEnd)
        setServerDateErrors({ start: null, end: null })
        if (data.pendingRequestId !== null) {
          setCompletionNotice({ search: location.search, text: t('Your report is being generated. It will appear here in a few seconds; 1 credit is used only once it is ready.'), error: false })
        } else if (data.status === 'emailed') {
          setNotice({ search: location.search, text: t('The report is being sent to {0}. It should arrive in a few minutes.', data.page.maskedEmail ?? ''), error: false })
        } else if (data.status === 'email-unavailable') {
          setNotice({ search: location.search, text: t('Sending by email is not available at the moment. You can still open the PDF.'), error: true })
        } else if (data.status === 'request-failed') {
          setCompletionNotice({ search: location.search, text: t('The report could not be generated. No credit was used. Please try again.'), error: true })
        }
        if (data.weeklySummaryStatus === 'enabled') setWeeklyNotice({ search: location.search, text: t('Weekly summary enabled.'), error: false })
        else if (data.weeklySummaryStatus === 'disabled') setWeeklyNotice({ search: location.search, text: t('Weekly summary disabled.'), error: false })
        else if (data.weeklySummaryStatus === 'unavailable') {
          setWeeklyNotice({ search: location.search, text: t('The weekly summary could not be enabled. Check your email address or try again later.'), error: true })
        }
      })
      .catch((error: unknown) => {
        deleteScreenCache(cacheKey)
        if (!current) return
        setState({ status: 'error', notFound: error instanceof ApiError && error.status === 404 })
      })
    return () => { current = false }
    // lang : un changement de langue recharge le rapport sélectionné (gardé dans location.search) dans la nouvelle langue
  }, [lang, location.search, reload, t, cacheKey])

  // Les anciens liens MVC avec un id ou un requestId arrivent ici directement. Le statut est sondé jusqu'à la fin.
  const pendingRequestId = state.status === 'ready' ? state.data.pendingRequestId : null
  useEffect(() => {
    if (pendingRequestId === null) return
    let stopped = false
    let checking = false
    let reloadTimer: number | undefined
    const check = async () => {
      if (stopped || checking) return
      checking = true
      try {
        const result = await getReportStatus(pendingRequestId)
        if (result.ready && !stopped) {
          setCompletionNotice({ search: location.search, text: t('Your report is ready.'), error: false })
          reloadTimer = window.setTimeout(reloadPage, 650)
          stopped = true
        }
      } catch (error: unknown) {
        if (!stopped && error instanceof ApiError && error.status === 404) {
          setCompletionNotice({ search: location.search, text: t('The report could not be generated. No credit was used. Please try again.'), error: true })
          reloadTimer = window.setTimeout(reloadPage, 650)
          stopped = true
        }
      } finally { checking = false }
    }
    void check()
    const timer = window.setInterval(() => { void check() }, 2500)
    return () => { stopped = true; window.clearInterval(timer); if (reloadTimer !== undefined) window.clearTimeout(reloadTimer) }
  }, [location.search, pendingRequestId, reloadPage, t])

  // La pastille du menu utilise les mesures fractionnaires pour glisser entre les liens.
  // On reprend le même mouvement pour garder une transition fluide entre les périodes.
  useLayoutEffect(() => {
    const group = periodRef.current
    if (!group) return
    let frame = 0
    const place = () => {
      const active = group.querySelector<HTMLButtonElement>('.st-period__btn[aria-pressed="true"]')
      if (!active) { group.removeAttribute('data-st-period-pill'); return }
      const button = active.getBoundingClientRect()
      const box = group.getBoundingClientRect()
      group.style.setProperty('--st-period-x', `${button.left - box.left - group.clientLeft + group.scrollLeft}px`)
      group.style.setProperty('--st-period-w', `${button.width}px`)
      if (!group.hasAttribute('data-st-period-pill')) {
        group.setAttribute('data-st-period-pill', '')
        frame = requestAnimationFrame(() => group.setAttribute('data-st-period-pill', 'ready'))
      }
    }
    place()
    const observer = new ResizeObserver(place)
    observer.observe(group)
    group.querySelectorAll('.st-period__btn').forEach((button) => observer.observe(button))
    void document.fonts?.ready.then(place)
    return () => { observer.disconnect(); cancelAnimationFrame(frame) }
  }, [lang, maxQuickRange, preset])

  const pendingCount = state.status === 'ready' ? state.data.page.reports.filter((report) => report.isPending).length : 0
  const onReportUpdated = useCallback((update: { reportId: number; status: 'ready' | 'failed' }) => {
    if (state.status !== 'ready' || !state.data.page.reports.some((report) => report.id === update.reportId && report.isPending)) return
    if (new URLSearchParams(location.search).get('requestId') === String(update.reportId)) {
      setCompletionNotice(update.status === 'ready'
        ? { search: location.search, text: t('Your report is ready.'), error: false }
        : { search: location.search, text: t('The report could not be generated. No credit was used. Please try again.'), error: true })
    }
    window.setTimeout(reloadPage, update.status === 'ready' ? 650 : 1200)
  }, [location.search, reloadPage, state, t])
  useReportLive(pendingCount > 0, onReportUpdated)

  useEffect(() => {
    if (location.search && new URLSearchParams(location.search).get('weeklyStatus') && state.status === 'ready') {
      document.getElementById('weekly-summary')?.scrollIntoView({ block: 'start' })
    }
  }, [location.search, state])

  const data = state.status === 'ready' ? state.data : null
  const page = data?.page ?? null
  const dateIssue = data ? validateRange(start, end, page!.today, data.maxRangeDays, i18n) : null
  const previewCount = dateIssue === null && start && end ? daysBetween(start, end) : null
  const rangeMessage = dateIssue?.message ?? (previewCount === 1
    ? t('Up to 1 night will be analysed.')
    : previewCount !== null ? t('Up to {0} nights will be analysed.', number(previewCount)) : '')
  const activeNotice = notice?.search === location.search ? notice : null
  const generationFeedback = submitError?.search === location.search ? { text: submitError.text, error: true }
    : completionNotice?.search === location.search ? completionNotice : null
  const generationBusy = submitBusy || pendingRequestId !== null || pendingCount > 0
  const canGenerate = page?.generationAvailable === true && page.availableCredits >= 1

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (!data || !canGenerate || generationBusy) return
    const issue = validateRange(start, end, page!.today, data.maxRangeDays, i18n)
    if (issue) {
      setSubmitError({ search: location.search, text: issue.message })
      return
    }
    setSubmitError(null)
    setServerDateErrors({ start: null, end: null })
    setSubmitBusy(true)
    try {
      const result = await createReport(start, end, lang)
      setNotice(null)
      setCompletionNotice(null)
      navigate(`${appRoutes.reports}?requestId=${result.id}`)
    } catch (error: unknown) {
      if (error instanceof ApiError) {
        const startError = fieldErrors(error, 'DateRangeStart')
        const endError = fieldErrors(error, 'DateRangeEnd')
        setServerDateErrors({ start: startError, end: endError })
        setSubmitError({ search: location.search, text: fieldErrors(error, '') ?? error.title ?? t('The report was not requested. Check the dates below.') })
      } else {
        setSubmitError({ search: location.search, text: t('The server could not be reached. Check your connection, then try again.') })
      }
      setSubmitBusy(false)
    }
  }

  const email = async (id: number) => {
    if (emailBusy) return
    setEmailBusy(true)
    try {
      const result = await sendReportEmail(id, lang)
      setNotice(result.status === 'emailed'
        ? { search: location.search, text: t('The report is being sent to {0}. It should arrive in a few minutes.', page?.maskedEmail ?? ''), error: false }
        : { search: location.search, text: t('Sending by email is not available at the moment. You can still open the PDF.'), error: true })
    } catch (error: unknown) {
      setNotice({ search: location.search, text: errorMessage(error, t('The email could not be sent. Check your connection, then try again.')), error: true })
    } finally { setEmailBusy(false) }
  }

  const toggleWeeklySummary = async (enabled: boolean) => {
    if (weeklyBusy) return
    setWeeklyBusy(true)
    try {
      const result = await setWeeklySummary(enabled)
      setWeeklySubscribedOverride({ search: location.search, value: result.subscribed })
      setWeeklyNotice(result.status === 'enabled'
        ? { search: location.search, text: t('Weekly summary enabled.'), error: false }
        : result.status === 'disabled'
          ? { search: location.search, text: t('Weekly summary disabled.'), error: false }
          : { search: location.search, text: t('The weekly summary could not be enabled. Check your email address or try again later.'), error: true })
    } catch (error: unknown) {
      setWeeklyNotice({ search: location.search, text: errorMessage(error, t('The weekly summary could not be updated. Check your connection, then try again.')), error: true })
    } finally { setWeeklyBusy(false) }
  }

  const openPdf = async (id: number) => {
    const pdfWindow = window.open('', '_blank')
    if (pdfWindow) pdfWindow.opener = null
    try {
      const blob = await getReportPdf(id, lang)
      const url = URL.createObjectURL(blob)
      if (pdfWindow) {
        pdfWindow.location.href = url
        window.setTimeout(() => URL.revokeObjectURL(url), 60_000)
      } else {
        const link = document.createElement('a')
        link.href = url
        link.download = 'sleeptrack-report.pdf'
        link.click()
        window.setTimeout(() => URL.revokeObjectURL(url), 1000)
      }
    } catch (error: unknown) {
      pdfWindow?.close()
      setNotice({ search: location.search, text: errorMessage(error, t('The PDF could not be opened. Check your connection, then try again.')), error: true })
    }
  }

  const changeDate = (field: 'start' | 'end', value: string) => {
    if (field === 'start') setStart(value)
    else setEnd(value)
    setPreset(null)
    setSubmitError(null)
    setServerDateErrors({ start: null, end: null })
  }

  if (state.status === 'loading') {
    return <div className="container-xxl st-reports"><h1 className="st-reports__title">{t('Sleep reports')}</h1><DelayedLoading active text="Loading reports…" /></div>
  }
  if (state.status === 'error') {
    const message = state.notFound ? t('This report does not exist.') : t('The reports could not be loaded. Check your connection, then try again.')
    return (
      <div className="container-xxl st-reports">
        <h1 className="st-reports__title">{t('Sleep reports')}</h1>
        <div className="st-app-state st-app-state--error" role="alert">
          <p>{message}</p>
          <button type="button" className="btn btn-st-ghost" onClick={reloadPage}>{t('Try again')}</button>
        </div>
      </div>
    )
  }

  const currentWeeklySubscribed = weeklySubscribedOverride?.search === location.search
    ? weeklySubscribedOverride.value : page!.weeklySummarySubscribed
  const showWeeklySummary = currentWeeklySubscribed || (data!.weeklySummaryAvailable && page!.maskedEmail !== null) || data!.weeklySummaryStatus !== null

  return (
    <div className="container-xxl st-reports">
      <header className="st-reports__head">
        <div>
          <h1 className="st-reports__title">{t('Sleep reports')}</h1>
          <p className="st-reports__sub">{t('An analysis of your nights over the period of your choice, as a PDF.')}</p>
        </div>
        <div className="st-balance">
          <p className="st-balance__value">{t(page!.creditBalance === 1 ? '{0} credit' : '{0} credits', number(page!.creditBalance))}</p>
          {pendingCount > 0 && <p className="st-balance__note">{t('Including {0} for reports being generated', t(pendingCount === 1 ? '{0} credit' : '{0} credits', number(pendingCount)))}</p>}
          <a className="st-link" href={appRoutes.credits} onClick={(event) => followLink(event, appRoutes.credits)}>{t('Buy credits')}</a>
        </div>
      </header>

      {activeNotice && <p className={`st-status${activeNotice.error ? ' st-status--error' : ''}`} role="status">{activeNotice.text}</p>}

      <div className="st-reports__layout">
        <div className="st-reports__side">
          <section className="st-card" aria-labelledby="st-new-title">
            <h2 className="st-card__title" id="st-new-title">{t('New report')}</h2>
            <p className="st-card__intro">{t('Each report costs 1 credit. It is only used once the report is generated.')}</p>
            <form className="st-new" noValidate onSubmit={submit}>
              <fieldset className="st-presets">
                <legend className="st-label">{t('Quick period')}</legend>
                <div className="st-period" ref={periodRef} role="group" aria-label={t('Quick period')}>
                  {[7, 30, data!.maxRangeDays].filter((days, index, all) => all.indexOf(days) === index).map((days) => (
                    <button key={days} type="button" className="st-period__btn" aria-pressed={preset === days}
                            onClick={() => {
                              const last = end && end <= page!.today ? end : page!.today
                              setEnd(last)
                              setStart(addDays(last, -(days - 1)))
                              setPreset(days)
                              setSubmitError(null)
                              setServerDateErrors({ start: null, end: null })
                            }}>{t('{0} days', number(days))}</button>
                  ))}
                </div>
              </fieldset>
              <div className="st-dates">
                <div>
                  <label className="st-label" htmlFor="st-report-start">{t('From')}</label>
                  <input id="st-report-start" className="form-control" type="date" value={start} max={page!.today} required
                         aria-invalid={dateIssue?.field === 'start' || serverDateErrors.start ? 'true' : undefined}
                         aria-describedby={`st-range-msg${serverDateErrors.start ? ' st-start-error' : ''}`}
                         onChange={(event) => changeDate('start', event.currentTarget.value)} />
                  {serverDateErrors.start && <p className="st-error" id="st-start-error">{serverDateErrors.start}</p>}
                </div>
                <div>
                  <label className="st-label" htmlFor="st-report-end">{t('To')}</label>
                  <input id="st-report-end" className="form-control" type="date" value={end} max={page!.today} required
                         aria-invalid={dateIssue?.field === 'end' || serverDateErrors.end ? 'true' : undefined}
                         aria-describedby={`st-range-msg${serverDateErrors.end ? ' st-end-error' : ''}`}
                         onChange={(event) => changeDate('end', event.currentTarget.value)} />
                  {serverDateErrors.end && <p className="st-error" id="st-end-error">{serverDateErrors.end}</p>}
                </div>
              </div>
              <p className={`st-field-msg${dateIssue ? ' is-error' : ''}`} id="st-range-msg" aria-live="polite">
                {dateIssue?.message ?? rangeMessage}
              </p>
              <button type="submit" className="btn btn-st st-new__submit" disabled={!canGenerate || generationBusy}
                      aria-describedby={`st-generation-feedback${canGenerate ? '' : ' st-blocked'}`} aria-busy={generationBusy}>
                {generationBusy ? t('Report in progress…') : t('Generate the report')}{' '}
                {!generationBusy && <span className="st-cost">{t('{0} credit', number(1))}</span>}
              </button>
              <div className="st-generation-feedback">
                <p className="st-generation-feedback__space" aria-hidden="true">
                  {t('Your report is being generated. It will appear here in a few seconds; 1 credit is used only once it is ready.')}
                </p>
                <p id="st-generation-feedback" className={`st-generation-feedback__message${generationFeedback?.error ? ' st-generation-feedback__message--error' : ''}`}
                   role="status" aria-live="polite" aria-atomic="true">
                  {submitBusy ? t('Sending your request…') : generationFeedback?.text ?? ''}
                </p>
              </div>
              {!page!.generationAvailable ? (
                <p className="st-blocked" id="st-blocked">{t('Report generation is not available at the moment. No credit will be used.')}</p>
              ) : page!.availableCredits < 1 ? (
                <p className="st-blocked" id="st-blocked">
                  {pendingCount > 0 ? t('Your credits are reserved for the report being generated.') : t('Your balance is 0 credits.')}{' '}
                  <a href={appRoutes.credits} onClick={(event) => followLink(event, appRoutes.credits)}>{t('Buy 30 credits (US$10)')}</a>
                </p>
              ) : null}
            </form>
          </section>

          {showWeeklySummary && (
            <section id="weekly-summary" className="st-card" aria-labelledby="st-weekly-summary-title">
              <h2 className="st-card__title" id="st-weekly-summary-title">{t('Weekly summary by email')}</h2>
              <p className="st-card__intro">{t('Each week with recorded scores, get your average sleep score and its change from the previous week.')}</p>
              {weeklyNotice?.search === location.search && <p className={`st-status${weeklyNotice.error ? ' st-status--error' : ''}`} role="status">{weeklyNotice.text}</p>}
              {currentWeeklySubscribed || (data!.weeklySummaryAvailable && page!.maskedEmail !== null) ? (
                <div className="st-new">
                  {currentWeeklySubscribed ? (
                    <>
                      <p className="st-card__intro mb-0">{t('Sending to {0}', page!.maskedEmail ?? '')}</p>
                      <button type="button" className="btn btn-st-ghost" disabled={weeklyBusy} onClick={() => void toggleWeeklySummary(false)}>
                        {weeklyBusy ? t('Saving…') : t('Disable weekly summary')}
                      </button>
                    </>
                  ) : (
                    <button type="button" className="btn btn-st-ghost" disabled={weeklyBusy} onClick={() => void toggleWeeklySummary(true)}>
                      {weeklyBusy ? t('Saving…') : t('Enable for {0}', page!.maskedEmail ?? '')}
                    </button>
                  )}
                </div>
              ) : null}
            </section>
          )}

          <section className="st-card" aria-labelledby="st-history-title">
            <h2 className="st-card__title" id="st-history-title">{t('My reports')}</h2>
            {page!.reports.length === 0 ? <p className="st-card__intro mb-0">{t('Your reports will appear here once generated.')}</p> : (
              <ul className="st-history list-unstyled">
                {page!.reports.map((report) => {
                  const range = `${displayDate(report.start, lang)} – ${displayDate(report.end, lang)}`
                  if (report.isPending) {
                    const refreshUrl = `${appRoutes.reports}?requestId=${report.id}`
                    return (
                      <li key={report.id}>
                        <div className="st-history__item is-pending">
                          <span className="st-history__range">{range}</span>
                          <span className="st-history__meta">{t('Being generated…')}
                            <a className="st-link" href={refreshUrl} onClick={(event) => followLink(event, refreshUrl)}>{t('Refresh')}</a>
                          </span>
                        </div>
                      </li>
                    )
                  }
                  const current = page!.selected?.id === report.id
                  const reportUrl = `${appRoutes.reports}?id=${report.id}`
                  return (
                    <li key={report.id}>
                      <a className={`st-history__item${current ? ' is-current' : ''}`} href={reportUrl}
                         onClick={(event) => followLink(event, reportUrl)} aria-current={current ? 'page' : undefined}>
                        <span className="st-history__range">{range}</span>
                        <span className="st-history__meta">{report.nights !== null ? `${nights(report.nights)} · ` : ''}{t('generated on {0}', displayTimestamp(report.createdAt, lang))}</span>
                        <span className="st-history__score" aria-label={report.averageScore === null
                          ? t('No score') : t('Average score {0}/100', number(report.averageScore))}>{number(report.averageScore)}</span>
                      </a>
                    </li>
                  )
                })}
              </ul>
            )}
          </section>
        </div>

        {page!.selected?.scores ? (
          <ReportContent report={page!.selected} page={page!} onPdf={() => openPdf(page!.selected!.id)}
                         onEmail={() => void email(page!.selected!.id)} emailBusy={emailBusy} />
        ) : (
          <section className="st-card st-report st-report--empty" aria-labelledby="st-empty-title">
            <h2 className="st-report__title" id="st-empty-title">{t('Your first report')}</h2>
            <p className="st-report__meta">{t('Choose a period and generate a report. It will contain:')}</p>
            <ul className="st-empty__list">
              <li>{t('your average Sleep Score, duration and quality over the period;')}</li>
              <li>{t('the breakdown of the score: duration, quality and routine;')}</li>
              <li>{t('your score night by night;')}</li>
              <li>{t('your average Habit Score and how your habits relate to the following night;')}</li>
              <li>{t('a summary and recommendations written from these figures;')}</li>
              <li>{t('a PDF to download.')}</li>
            </ul>
            <p className="st-advice__disclaimer">{t('SleepTrack provides tracking and information, never a medical diagnosis.')}</p>
          </section>
        )}
      </div>
    </div>
  )
}

function ReportContent({ report, page, onPdf, onEmail, emailBusy }: {
  report: ReportDetail
  page: ReportsPageResponse['page']
  onPdf: () => Promise<void>
  onEmail: () => void
  emailBusy: boolean
}) {
  const i18n = useI18n()
  const { t, lang, duration, number, nights } = i18n
  const { scores, recommendations } = report
  const [pdfBusy, setPdfBusy] = useState(false)
  const nightPages = usePagination(scores.nightList.length, 10)
  const visibleNights = scores.nightList.slice(nightPages.offset, nightPages.offset + 10)
  const habitSuggestion = useMemo(() => {
    const candidate = scores.habitLinks?.habits
      .filter((habit) => habit.status === 'lower' && ['late-caffeine', 'alcohol', 'screens'].includes(habit.key))
      .reduce<HabitLink | null>((lowest, habit) => !lowest || (habit.difference ?? 0) < (lowest.difference ?? 0) ? habit : lowest, null) ?? null
    if (!candidate) return null
    if (candidate.key === 'late-caffeine') return t('Try avoiding caffeine after {0} for a few days, then compare your Sleep Scores in SleepTrack.', localizedClock(candidate.threshold, lang))
    if (candidate.key === 'alcohol') return t('Try a few days without alcohol, then compare your Sleep Scores in SleepTrack.')
    return t('Try keeping screen time before bed below {0} minutes for a few days, then compare your Sleep Scores in SleepTrack.', candidate.threshold)
  }, [lang, scores.habitLinks, t])
  const habitScore = scores.habitScore === null ? null : scores.habitScore.averageScore === null
    ? t('No Habit Score is available for this period.')
    : scores.habitScore.scoredDays === 1
      ? t('Average Habit Score: {0}/100 from 1 logged day.', formatDecimal(scores.habitScore.averageScore, lang))
      : t('Average Habit Score: {0}/100 from {1} logged days.', formatDecimal(scores.habitScore.averageScore, lang), number(scores.habitScore.scoredDays))

  const openPdf = async () => {
    setPdfBusy(true)
    try { await onPdf() } finally { setPdfBusy(false) }
  }

  const range = t('From {0} to {1}', displayDate(scores.start, lang, { day: 'numeric', month: 'long', year: 'numeric' }), displayDate(scores.end, lang, { day: 'numeric', month: 'long', year: 'numeric' }))
  const decimal = (value: number | null) => formatDecimal(value, lang)
  const percent = (value: number | null, max: number) => `${value === null ? 0 : Math.max(0, Math.min(100, value / max * 100))}%`

  return (
    <article className="st-card st-report" aria-labelledby="st-report-title">
      <header className="st-report__head">
        <div>
          <h2 className="st-report__title" id="st-report-title">{range}</h2>
          <p className="st-report__meta">{t('Nights analysed: {0} · generated on {1}', number(scores.nights), displayTimestamp(report.createdAt, lang))}</p>
          {/* Assistance (issue #109) : ouvre une demande « Rapports » avec ce rapport joint */}
          <a className="st-link st-report__problem" href={appRoutes.newSupportRequest(report.id)}
             onClick={(e) => followLink(e, appRoutes.newSupportRequest(report.id))}>{t('Report a problem with this report')}</a>
        </div>
        <div className="st-report__actions">
          <button type="button" className="btn btn-st" onClick={() => void openPdf()} disabled={pdfBusy}>
            <PdfIcon />{t('Open PDF in a new tab')}
          </button>
          {page.emailAvailable && (
            <button type="button" className="btn btn-st-ghost" onClick={onEmail} disabled={emailBusy} aria-describedby="st-email-to">
              <EmailIcon />{emailBusy ? t('Sending…') : t('Send by email')}
            </button>
          )}
        </div>
      </header>
      {page.emailAvailable && <p className="st-report__to" id="st-email-to">{t('Sent to your account address: {0}', page.maskedEmail ?? '')}</p>}

      <dl className="st-report__kpis">
        <div className="st-kpi"><dt className="st-kpi__label">{t('Average score')}</dt><dd className="st-kpi__value">{number(scores.averageScore)}<small>/100</small></dd></div>
        <div className="st-kpi"><dt className="st-kpi__label">{t('Average duration')}</dt><dd className="st-kpi__value">{duration(scores.averageSleepMinutes)}</dd></div>
        <div className="st-kpi"><dt className="st-kpi__label">{t('Average quality')}</dt><dd className="st-kpi__value">{decimal(scores.averageQuality)}<small>/10</small></dd></div>
      </dl>

      <div className="st-report__grid">
        <section aria-labelledby="st-parts-title">
          <h3 className="st-report__h3" id="st-parts-title">{t('Score breakdown')}</h3>
          <dl className="st-parts">
            <ScorePart label={t('Duration')} value={scores.averageDurationScore} max={componentMaxima.duration} format={decimal} percent={percent} />
            <div className="st-part">
              <dt>{t('Quality')}</dt>
              <dd><span className="st-part__num">{decimal(scores.averageQualityScore)}<small>/{componentMaxima.quality}</small></span><Meter value={percent(scores.averageQualityScore, componentMaxima.quality)} /></dd>
              {scores.averageSubjectivePoints !== null && <dd className="st-part__detail">{t('Perceived {0}/15 · efficiency {1}/10 · rest {2}/5', decimal(scores.averageSubjectivePoints), decimal(scores.averageEfficiencyPoints), decimal(scores.averageRefreshmentPoints))}</dd>}
            </div>
            <ScorePart label={t('Routine')} value={scores.averageRoutineScore} max={componentMaxima.routine} format={decimal} percent={percent} />
          </dl>
          <p className="st-card__note">{t('Averages over the period. Actual sleep: time in bed, minus the time to fall asleep and 5 minutes per awakening. Regularity: standard deviation of ± {0} min at bedtime and ± {1} min at wake-up.', number(scores.bedtimeStdDevMinutes), number(scores.wakeTimeStdDevMinutes))}</p>
        </section>
        <section aria-labelledby="st-trend-title">
          <h3 className="st-report__h3" id="st-trend-title">{t('Score per night')}</h3>
          <div className="st-chart"><ReportChart nights={scores.nightList} /></div>
        </section>
      </div>

      <details className="st-data">
        <summary>{t('Show the data')}</summary>
        <Pagination page={nightPages.page} pageCount={nightPages.pageCount} setPage={nightPages.setPage} />
        <div className="table-responsive">
          <table className="table table-sm st-data__table">
            <caption>{t('Night by night')}</caption>
            <thead><tr>
              <th scope="col">{t('Night')}</th><th scope="col" className="text-end">{t('Actual sleep time')}</th>
              <th scope="col" className="text-end">{t('Quality')}</th><th scope="col" className="text-end">{t('Sleep Score')}</th>
              {scores.version >= 2 && <th scope="col" className="text-end">{t("Previous day's Habit Score")}</th>}
            </tr></thead>
            <tbody>{visibleNights.map((night) => (
              <tr key={night.date}>
                <th scope="row">{formatDayShort(night.date, lang)}</th>
                <td className="text-end">{duration(night.sleepMinutes)}</td>
                <td className="text-end">{number(night.qualityRating)}/10</td>
                <td className="text-end">{night.score === null ? t('Not calculated yet') : `${number(night.score)}/100`}</td>
                {scores.version >= 2 && <td className="text-end">{night.previousHabitScore === null ? '—' : `${number(night.previousHabitScore)}/100`}</td>}
              </tr>
            ))}</tbody>
          </table>
        </div>
      </details>

      {scores.habitLinks && (
        <section className="st-habits" aria-labelledby="st-habits-title">
          <h3 className="st-report__h3" id="st-habits-title">{t('Habits and the following night')}</h3>
          {habitScore && <p className="mb-2 fw-semibold">{habitScore}</p>}
          <p className="st-card__note mt-0 mb-2">{t('The comparison uses your Sleep Score the following night.')}{' '}{t('This is an association observed in your own entries, not a cause or a medical diagnosis.')}</p>
          {scores.habitLinks.habits.filter((habit) => habit.status !== 'insufficient').length > 0 ? (
            <ul className="st-habits__list list-unstyled" role="list">
              {scores.habitLinks.habits.filter((habit) => habit.status !== 'insufficient').map((habit) => (
                <li key={habit.key} className="st-habits__row">
                  <span className="st-habits__label">{habitLabel(habit, i18n)}</span>
                  <span className="st-habits__diff">{habit.status === 'higher' ? t('{0} points higher', number(Math.abs(habit.difference ?? 0)))
                    : habit.status === 'lower' ? t('{0} points lower', number(Math.abs(habit.difference ?? 0))) : t('No clear difference')}</span>
                  <span className="st-habits__figures">{t('With this habit {0}/100 ({1}) · without {2}/100 ({3})', decimal(habit.averageWith), nights(habit.nightsWith), decimal(habit.averageWithout), nights(habit.nightsWithout))}</span>
                </li>
              ))}
            </ul>
          ) : (
            <p className="st-habits__empty">{t('Not enough nights in this period to compare a habit: at least {0} nights with it and {0} without are needed, each preceded by a habits day.', number(scores.habitLinks.minimumNightsPerSide))}</p>
          )}
          {habitSuggestion && <p className="mb-0 mt-2">{habitSuggestion}</p>}
        </section>
      )}

      <section className="st-advice" aria-labelledby="st-advice-title">
        <div className="st-advice__head">
          <h3 className="st-report__h3" id="st-advice-title">{t('Summary and recommendations')}</h3>
          <span className="st-chip">{t(recommendations.summaryFromScores
            ? 'Summary written from your scores (AI text in the original language only)'
            : recommendations.source === 'demo'
              ? 'Demonstration text written from your scores (no AI provider configured)' : 'Written by AI from your scores')}</span>
        </div>
        <p className="st-advice__summary">{recommendations.summary}</p>
        <ol className="st-advice__list">{recommendations.items.map((item, index) => <li key={`${item.title}-${index}`}><strong>{item.title}</strong> {item.text}</li>)}</ol>
        <p className="st-advice__disclaimer">{t(recommendations.source === 'demo'
          ? 'SleepTrack provides tracking and information, never a medical diagnosis. The score is calculated by SleepTrack.'
          : 'SleepTrack provides tracking and information, never a medical diagnosis. The score is calculated by SleepTrack; the AI only summarises it.')}</p>
      </section>
    </article>
  )
}

function formatDayShort(iso: string, lang: I18n['lang']): string {
  return new Intl.DateTimeFormat(lang, { weekday: 'short', day: 'numeric', month: 'short', timeZone: 'UTC' })
    .format(new Date(`${iso}T00:00:00Z`))
}

function localizedClock(threshold: string, lang: I18n['lang']): string {
  const [hour, minute] = threshold.split(':').map(Number)
  if (!Number.isFinite(hour) || !Number.isFinite(minute)) return threshold
  return new Intl.DateTimeFormat(lang, { hour: 'numeric', minute: '2-digit', timeZone: 'UTC' })
    .format(new Date(Date.UTC(2000, 0, 1, hour, minute)))
}

function habitLabel(habit: HabitLink, i18n: I18n): string {
  const { t, lang } = i18n
  switch (habit.key) {
    case 'late-caffeine': return t('Caffeine after {0}', localizedClock(habit.threshold, lang))
    case 'alcohol': return t('Alcohol (1 drink or more)')
    case 'screens': return t('Screens {0} min or more before bed', habit.threshold)
    case 'exercise': return t('Exercise {0} min or more', habit.threshold)
    case 'high-stress': return t('Stress {0}/10 or more', habit.threshold)
    case 'long-nap': return t('Nap over {0} min', habit.threshold)
    default: return habit.key
  }
}

function ScorePart({ label, value, max, format, percent }: {
  label: string
  value: number | null
  max: number
  format: (value: number | null) => string
  percent: (value: number | null, max: number) => string
}) {
  return <div className="st-part"><dt>{label}</dt><dd><span className="st-part__num">{format(value)}<small>/{max}</small></span><Meter value={percent(value, max)} /></dd></div>
}

function Meter({ value }: { value: string }) {
  return <span className="st-meter" aria-hidden="true"><span style={{ '--st-meter': value } as React.CSSProperties} /></span>
}

function PdfIcon() {
  return <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M13 5h6v6m0-6-9 9m7-1v6H5V7h6" /></svg>
}

function EmailIcon() {
  return <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><rect x="3" y="5" width="18" height="14" rx="2" /><path d="m3 7 9 6 9-6" /></svg>
}
