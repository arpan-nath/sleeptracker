// Statistiques administratives : mêmes données, champs et classes que Views/Admin/_Statistics.cshtml.
// Les calculs et les autorisations restent dans AdminStatisticsService.
import { useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { getAdminStatistics, comparisonModes, statisticsPeriods, type AdminStatistics as Results, type StatisticsQuery, type StatisticsPoint } from '../api/admin'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { count, decimal2, shortDate, shortDateTime, signed } from './format'
import { deleteAdminCache, readAdminCache, writeAdminCache } from './adminCache'
import { DelayedLoading } from './adminLoading'
import StatisticsChart from './StatisticsChart'
import { statisticsPresets } from './statisticsPresets'
import { setSummarySelection } from './summarySelection'

type Metric = { key: keyof StatisticsPoint; label: MessageKey; measured?: boolean }
export default function AdminStatistics({ hasManualTestData = false }: { hasManualTestData?: boolean }) {
  const { t, lang } = useI18n()
  const defaultCacheKey = `stats:${lang}`
  const [query, setQuery] = useState<Partial<StatisticsQuery>>({})
  const [results, setResults] = useState<Results | null>(() => readAdminCache<Results>(defaultCacheKey))
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [failed, setFailed] = useState(false)
  const [loading, setLoading] = useState(() => !readAdminCache<Results>(defaultCacheKey))
  const [attempt, setAttempt] = useState(0)
  const [metricKey, setMetricKey] = useState<keyof StatisticsPoint>('registrations')
  useEffect(() => {
    let active = true
    if (query.from === '' || query.to === '') {
      // Une date effacée ne doit pas être remplacée silencieusement par la période par défaut du serveur.
      queueMicrotask(() => { if (active) { setResults(null); setErrors(Object.fromEntries(['from', 'to'].filter(k => query[k as 'from' | 'to'] === '').map(k => [k, [t('Choose a start date and an end date.')]]))); setLoading(false); setFailed(true) } })
      return () => { active = false }
    }
    const isDefault = Object.keys(query).length === 0
    getAdminStatistics(query).then(data => {
      if (isDefault) writeAdminCache(defaultCacheKey, data)
      if (!active) return
      setResults(data); setErrors({}); setFailed(false); setLoading(false)
    }).catch((error: unknown) => {
      if (isDefault) deleteAdminCache(defaultCacheKey)
      if (!active) return
      setResults(null); setErrors(error instanceof ApiError ? error.fieldErrors : {}); setFailed(true); setLoading(false)
    })
    return () => { active = false }
  }, [query, lang, t, attempt, defaultCacheKey])
  // Période des résultats affichés : le rapport IA de la colonne latérale la reprend (data-st-ai-selection dans Razor)
  useEffect(() => {
    // Filtres invalides ou chargement : la dernière période valide reste (comme Razor)
    if (results) setSummarySelection({
      from: results.from, to: results.to, period: statisticsPeriods[results.period] ?? 'Day',
      comparisonMode: comparisonModes[results.comparisonMode] ?? 'Previous',
      referenceFrom: results.comparison?.previousFrom ?? '', referenceTo: results.comparison?.previousTo ?? '',
    })
  }, [results])
  useEffect(() => () => setSummarySelection(null), [])
  const change = (field: keyof StatisticsQuery, value: string) => {
    setLoading(true)
    setQuery(current => ({ from: results?.from, to: results?.to, ...current, [field]: value }))
  }
  const field = (name: 'from' | 'to' | 'referenceFrom' | 'referenceTo', label: MessageKey, fallback = '') => <>
    <label className="form-label" htmlFor={`stats-${name}`}>{t(label)}</label>
    <input id={`stats-${name}`} type="date" lang={lang} className="form-control" value={query[name] ?? fallback}
      onChange={e => change(name, e.target.value)} aria-invalid={!!errors[name]} aria-describedby={`stats-${name}-error`} />
    <p id={`stats-${name}-error`} className="invalid-feedback d-block mb-0" aria-live="polite">{errors[name]?.join(' ')}</p>
  </>
  const metrics: Metric[] = []
  if (results?.access.accounts) metrics.push({ key: 'registrations', label: 'Registered accounts' })
  if (results?.access.reports) metrics.push({ key: 'reports', label: 'Completed reports' })
  if (results?.access.credits) metrics.push({ key: 'credits', label: 'Credits sold' })
  if (results?.access.accounts) metrics.push({ key: 'activeAccounts', label: 'Active accounts', measured: true })
  if (results?.access.articles) metrics.push({ key: 'articleViews', label: 'Article views', measured: true })
  const selected = metrics.find(m => m.key === metricKey) ?? metrics[0]
  const value = (point: StatisticsPoint, metric: Metric): number | null => metric.measured && !point.activityMeasured ? null : point[metric.key] as number | null
  // Totaux calculés par le service, disponibles même sans période de référence.
  const periodCards = (results?.observedMetrics ?? []).filter(metric =>
    (metric.label === 'Registered accounts' && results?.access.accounts)
    || (metric.label === 'Completed reports' && results?.access.reports)
    || (metric.label === 'Credits sold' && results?.access.credits))
  const comparison = results?.comparison
  const unequal = results && comparison && Date.parse(results.to) - Date.parse(results.from) !== Date.parse(comparison.previousTo) - Date.parse(comparison.previousFrom)
  const mode = query.comparisonMode ?? 'Previous'
  if (results?.access.hasPeriodStatistics === false) return null
  return <section className="st-admin__section-block st-stats" aria-labelledby="admin-stats-title" aria-busy={loading}>
    <div className="st-admin__section-head"><h2 id="admin-stats-title" className="st-admin__h2">{t('Activity by period')}</h2></div>
    <form className="st-admin__panel mb-3" onSubmit={e => e.preventDefault()}>
      <div className="row g-3">
        <fieldset className="col-12">
          <legend className="st-admin__h2 mb-2">{t('Quick period')}</legend>
          <div className="d-flex flex-wrap gap-2">
            {statisticsPresets().map(preset => {
              const active = (query.from ?? results?.from) === preset.from && (query.to ?? results?.to) === preset.to
              return <button key={preset.label} type="button" className={`btn ${active ? 'btn-st' : 'btn-st-ghost'}`}
                aria-pressed={active} onClick={() => {
                  setLoading(true)
                  setQuery(current => ({ ...current, from: preset.from, to: preset.to }))
                }}>{t(preset.label)}</button>
            })}
          </div>
        </fieldset>
        <div className="col-12"><h3 className="st-admin__h2">{t('Analyzed period')}</h3></div>
        <div className="col-12 col-sm-6 col-xl-3">{field('from', 'Start date', results?.from)}</div>
        <div className="col-12 col-sm-6 col-xl-3">{field('to', 'End date', results?.to)}</div>
        <div className="col-12 col-sm-6 col-xl-3"><label className="form-label" htmlFor="stats-period">{t('Group by')}</label>
          <select id="stats-period" className="form-select" value={query.period ?? 'Day'} onChange={e => change('period', e.target.value)}>
            {statisticsPeriods.map(p => <option key={p} value={p}>{t(`StatisticsPeriod.${p}`)}</option>)}
          </select></div>
        <div className="col-12 col-sm-6 col-xl-3"><label className="form-label" htmlFor="stats-mode">{t('Comparison mode')}</label>
          <select id="stats-mode" className="form-select" value={mode} onChange={e => change('comparisonMode', e.target.value)}>
            {comparisonModes.map(m => <option key={m} value={m}>{t(`StatisticsComparisonMode.${m}`)}</option>)}
          </select></div>
        {mode === 'Custom' && <fieldset className="col-12"><legend className="st-admin__h2">{t('Reference period')}</legend>
          <p className="st-admin__count">{t('Custom mode uses these dates. Previous period automatically uses the immediately preceding interval of equal duration.')}</p>
          <div className="row g-3"><div className="col-12 col-sm-6">{field('referenceFrom', 'Start date')}</div><div className="col-12 col-sm-6">{field('referenceTo', 'End date')}</div></div>
        </fieldset>}
        <div className="col-12">
          <p className="st-admin__count">
            {t('Dates use UTC. Weeks start on Monday. The first and last periods may be partial.')}{' '}
            {t('Select up to 10 years, or up to 367 days with daily grouping.')}
          </p>
        </div>
      </div>
    </form>
    <DelayedLoading active={loading && !results} card />
    {failed && <div className="st-admin__card st-admin__section mb-3" role="alert"><p className="mb-2">{t('Check the highlighted fields before continuing.')}</p>
      {Object.keys(errors).length === 0 && <><p className="st-admin__count mb-3">{t('The server could not be reached. Check your connection, then try again.')}</p><button className="btn btn-st-ghost" onClick={() => { setLoading(true); setAttempt(n => n + 1) }}>{t('Try again')}</button></>}
    </div>}
    {results && <>
      <div className="row g-3 st-admin__metrics" aria-label={t('Analyzed period')} aria-busy={loading}>
        {periodCards.map(metric => (
          <div className="col-12 col-md-4" key={metric.label}>
            <div className="st-admin__metric">
              <h3 className="h6 m-0 fw-semibold">{t((metric.label === 'Completed reports' ? 'Generated reports' : metric.label) as MessageKey)}</h3>
              <p className="st-admin__number">{count(lang, metric.current)}</p>
              <p>{t('Analyzed period')}: {shortDate(lang, results.from)} — {shortDate(lang, results.to)} ({t('UTC')})</p>
              {!loading && !metric.currentComplete && <p className="st-admin__sub">{t('Incomplete period')}</p>}
            </div>
          </div>
        ))}
      </div>
      <div className="st-admin__card st-stats__method-card mt-3 mb-4">
        <details className="st-stats__method"><summary className="fw-semibold">{t('About these figures')}</summary>
          {hasManualTestData && <p className="st-admin__count">{t('This database contains manual test data. Statistics include fictitious accounts and purchases.')}</p>}
          <p className="st-admin__count">{results.collectionStartedAt ? t('Account activity and article views have been collected since {0} UTC. Earlier periods are unavailable; overlapping periods are partial.', shortDateTime(lang, results.collectionStartedAt)) : t('Account activity and article view collection has not started yet.')}</p>
          <p className="st-admin__count">{t('Active accounts are distinct signed-in accounts using a page or API. Article views include anonymous visits and reloads, not unique visitors.')}</p>
          <p className="st-admin__count">{t('Registrations count accounts still stored. Completed reports use their request date. Free credits are excluded.')}</p>
        </details>
      </div>
      <div className="st-admin__card mb-4">
        <div className="st-admin__section">
          <h3 className="st-admin__h2">{t(results.comparisonMode === 0 ? 'Comparison disabled' : 'Period comparison')}</h3>
          {comparison ? <>
            <p className="st-admin__note">{t('Analyzed: {0} to {1}. Reference: {2} to {3}. Dates in UTC.', shortDate(lang, results.from), shortDate(lang, results.to), shortDate(lang, comparison.previousFrom), shortDate(lang, comparison.previousTo))}</p>
            {unequal && <p className="st-admin__note">{t('These periods have different durations. Compare daily averages instead of totals. Daily averages are not available for distinct active accounts.')}</p>}
            {results.from <= comparison.previousTo && comparison.previousFrom <= results.to && <p className="st-admin__note">{t('These periods overlap: some events belong to both intervals.')}</p>}
            <p id="stats-comparison-help" className="st-admin__note">{t('Changes are unavailable for incomplete periods, including today. Percentages are unavailable when the reference value is zero.')}</p>
          </> : <p className="st-admin__note">{t(results.comparisonMode === 0 ? 'Only the analyzed period is shown. No comparison is sent to the AI.' : 'A previous period of equal duration is unavailable at the start of the calendar.')}</p>}
        </div>
        {comparison && (
          <div className="st-stats__scroll st-stats__scroll--bordered" role="region" aria-label={t('Period comparison')} aria-describedby="stats-comparison-help" tabIndex={0}>
            <table className="st-stats__table"><caption className="visually-hidden">{t('Period comparison')}</caption><thead><tr>
              {(['Chart metric', 'Analyzed period', 'Reference period', ...(unequal ? ['Analyzed average per day', 'Reference average per day', 'Daily average difference'] : ['Difference', 'Change (%)'])] as MessageKey[]).map(label => <th scope="col" key={label}>{t(label)}</th>)}
            </tr></thead><tbody>{comparison.metrics.map(row => <tr key={row.label}>
              <th scope="row">{t(row.label as MessageKey)}</th>
              <td>{count(lang, row.current)} {!row.currentComplete && <span className="st-admin__sub">({t('Incomplete period')})</span>}</td>
              <td>{count(lang, row.previous)} {!row.previousComplete && <span className="st-admin__sub">({t('Incomplete period')})</span>}</td>
              {unequal ? <><td>{decimal2(lang, row.currentDailyAverage)}</td><td>{decimal2(lang, row.previousDailyAverage)}</td><td>{signed(lang, row.dailyAverageDifference, 2)}</td></> : <><td>{signed(lang, row.difference)}</td><td>{row.percentChange == null ? '—' : `${signed(lang, row.percentChange, 0, 1)} %`}</td></>}
            </tr>)}</tbody></table>
          </div>
        )}
      </div>
      {selected && <div className="st-admin__card p-3">
        <label className="form-label" htmlFor="stats-metric">{t('Chart metric')}</label><select id="stats-metric" className="form-select" value={selected.key} onChange={e => setMetricKey(e.target.value as keyof StatisticsPoint)}>{metrics.map(m => <option key={m.key} value={m.key}>{t(m.label)}</option>)}</select>
        <StatisticsChart labels={results.points.map(p => shortDate(lang, p.start))} values={results.points.map(p => value(p, selected))} name={t(selected.label)} />
        {results.access.accounts && <p className="st-admin__count">{t('Distinct active accounts in this selection')}: <strong>{count(lang, results.points.some(p => p.activityMeasured) ? results.activeAccounts : null)}</strong></p>}
      </div>}
      <div className="st-admin__card p-3 mt-3">
        <details open><summary className="fw-semibold">{t('Data table')}</summary><div className="st-stats__scroll" role="region" aria-label={t('Activity by period')} tabIndex={0}>
          <table className="st-stats__table"><caption className="visually-hidden">{t('Activity by period')}</caption><thead><tr><th scope="col">{t('Period start')}</th>{metrics.map(m => <th scope="col" key={m.key}>{t(m.label)}</th>)}</tr></thead>
            <tbody>{results.points.map(p => <tr key={p.start}><th scope="row">{shortDate(lang, p.start)}</th>{metrics.map(m => <td key={m.key}>{count(lang, value(p, m))}</td>)}</tr>)}</tbody>
          </table></div></details>
      </div>
      {results.access.articles && <section className="st-admin__card st-admin__section mt-3">
        <h3 className="st-admin__h2 mb-2">{t('Most viewed articles in this selection')}</h3>
        {results.articles.length === 0 ? <p className="st-admin__note mb-0">{t('No article views recorded in this selection.')}</p> : <ol className="st-stats__articles mb-0">{results.articles.map(a => <li key={a.articleId}><span>{a.title ?? t('Deleted article')}</span><strong>{t('{0} views', count(lang, a.views))}</strong></li>)}</ol>}
      </section>}
    </>}
  </section>
}
