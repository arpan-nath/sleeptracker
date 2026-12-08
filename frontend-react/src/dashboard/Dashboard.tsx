// src/dashboard/Dashboard.tsx — tableau de bord React (issue #44) : mêmes contenus, classes et textes que /Dashboard
// (Views/Dashboard/Index.cshtml), à partir de GET /api/dashboard. Aucun calcul : tout vient du serveur.
// Mise à jour en direct : à chaque « ScoreUpdated » (SignalR), les chiffres sont relus auprès du serveur.
import { useCallback, useEffect, useEffectEvent, useRef, useState, type CSSProperties, type MouseEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { defaultPeriod, getDashboard, periods, type Dashboard as DashboardData } from '../api/dashboard'
import Pagination from '../Pagination'
import { usePagination } from '../usePagination'
import { useI18n } from '../i18n/context'
import { useChartAnimation } from '../glass/useChartAnimation'
import { localDate } from '../i18n/format'
import dashboardCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/dashboard.css?inline'
import { appRoutes, followLink } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { deleteScreenCache, readScreenCache, writeScreenCache } from '../shell/screenCache'
import { usePageStyles } from '../usePageStyles'
import { buildCharts, setHabitSeriesVisible } from './charts'
import Experiments from './Experiments'
import { useScoreLive } from './useScoreLive'

type State =
  | { status: 'loading' }
  | { status: 'error' }
  | { status: 'ready'; data: DashboardData }

function periodFromUrl(): number {
  const value = Number(new URLSearchParams(window.location.search).get('period'))
  return (periods as readonly number[]).includes(value) ? value : defaultPeriod
}

const PlusIcon = () => (
  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.4"
       strokeLinecap="round" aria-hidden="true">
    <path d="M12 5v14M5 12h14" />
  </svg>
)

export default function Dashboard() {
  usePageStyles(dashboardCss)
  const i18n = useI18n()
  const { t } = i18n
  const [period, setPeriod] = useState(periodFromUrl)
  const cacheKey = `dashboard:${period}`
  const [state, setState] = useState<State>(() => {
    const cached = readScreenCache<DashboardData>(cacheKey)
    return cached ? { status: 'ready', data: cached } : { status: 'loading' }
  })
  const [reload, setReload] = useState(0)
  const [liveMessage, setLiveMessage] = useState('')

  // Chargement (et rechargement après un score recalculé) ; les chiffres affichés restent pendant le rechargement.
  // Une requête remplacée (autre période, nouveau score, double montage de StrictMode) n'est pas annulée : sa réponse
  // est ignorée. Annulée, elle lèverait une TaskCanceledException côté serveur qui arrête le débogueur.
  useEffect(() => {
    let isCurrent = true
    getDashboard(period)
      .then((data) => {
        writeScreenCache(cacheKey, data)
        if (isCurrent) setState({ status: 'ready', data })
      })
      .catch((error: unknown) => {
        deleteScreenCache(cacheKey)
        if (!isCurrent) return
        console.warn('Tableau de bord indisponible', error instanceof ApiError ? error.status : error)
        setState((current) => (current.status === 'ready' ? current : { status: 'error' }))
      })
    return () => { isCurrent = false }
  }, [period, reload, cacheKey])

  // Retour arrière du navigateur entre les périodes
  useEffect(() => {
    const onPop = () => setPeriod(periodFromUrl())
    window.addEventListener('popstate', onPop)
    return () => window.removeEventListener('popstate', onPop)
  }, [])

  useScoreLive(
    useCallback(
      (scores) => {
        setReload((n) => n + 1)
        const at = new Date(scores[scores.length - 1].calculatedAt)
        const time = new Intl.DateTimeFormat(i18n.lang, { hour: '2-digit', minute: '2-digit' })
        // Vider puis remplir : un même texte répété est annoncé à nouveau par les lecteurs d'écran
        setLiveMessage('')
        window.setTimeout(
          () => setLiveMessage(i18n.t('Score updated at {0}.', Number.isNaN(at.getTime()) ? '' : time.format(at))),
          50,
        )
      },
      [i18n],
    ),
  )

  const choosePeriod = (event: MouseEvent<HTMLAnchorElement>, next: number) => {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.button !== 0) return
    event.preventDefault()
    if (next === period) return
    window.history.pushState(null, '', `?period=${next}`)
    setPeriod(next)
  }

  return (
    <div className="container-xxl st-dash">
      <Header data={state.status === 'ready' ? state.data : null} period={period} onPeriod={choosePeriod} />

      <DelayedLoading active={state.status === 'loading'} text="Loading your dashboard…" className="st-dash__state" />
      {state.status === 'error' && (
        <div className="st-card st-dash__state" role="alert">
          <p>{t('Your dashboard could not be loaded. Check your connection, then try again.')}</p>
          <button type="button" className="btn btn-st-ghost"
                  onClick={() => { setState({ status: 'loading' }); setReload((n) => n + 1) }}>
            {t('Try again')}
          </button>
        </div>
      )}
      {state.status === 'ready' && (state.data.totalNights > 0
        ? <Content data={state.data} liveMessage={liveMessage} />
        : <>
            <Empty />
            {/* Expérience en cours alors que toutes les nuits ont été supprimées : la carte reste pour pouvoir l'arrêter */}
            <Experiments refreshKey={state.data} onlyIfStarted />
          </>)}

      <p className="st-dash__disclaimer">{t('SleepTrack provides tracking and information, never a medical diagnosis.')}</p>
    </div>
  )
}

function Header({ data, period, onPeriod }: {
  data: DashboardData | null
  period: number
  onPeriod: (event: MouseEvent<HTMLAnchorElement>, period: number) => void
}) {
  const { t, nights, dayLong } = useI18n()
  const hasData = !!data && data.totalNights > 0
  return (
    <header className="st-dash__head">
      <div>
        <h1 className="st-dash__title">{t('My dashboard')}</h1>
        {hasData && data.lastNightDate && (
          <p className="st-dash__sub">{t('{0} recorded · last night on {1}', nights(data.totalNights), dayLong(data.lastNightDate))}</p>
        )}
      </div>
      <div className="st-dash__tools">
        {hasData && (
          <>
            <nav className="st-period" aria-label={t('Period shown')}>
              {periods.map((p) => (
                <a key={p} className="st-period__link" href={`?period=${p}`}
                   aria-current={p === period ? 'page' : undefined} onClick={(e) => onPeriod(e, p)}>
                  {t('{0} days', p)}
                </a>
              ))}
            </nav>
            {/* Masqué à l'état vide : le seul appel à l'action y est « Enregistrer ma première nuit » */}
            <a className="btn btn-st st-dash__cta" href={appRoutes.tracking} onClick={(e) => followLink(e, appRoutes.tracking)}>
              <PlusIcon />
              {t('Record a night')}
            </a>
          </>
        )}
      </div>
    </header>
  )
}

function Empty() {
  const { t } = useI18n()
  return (
    <section className="st-empty" aria-labelledby="st-empty-title">
      <div className="st-card st-empty__intro">
        <h2 className="st-empty__title" id="st-empty-title">{t('Welcome to SleepTrack')}</h2>
        <p className="st-empty__text">
          {t('Record your first night: your Sleep Score out of 100 (duration, quality and routine) will appear here, with your trends over 7, 30 and 90 days.')}
        </p>
        <a className="btn btn-st st-dash__cta" href={appRoutes.tracking} onClick={(e) => followLink(e, appRoutes.tracking)}>
          <PlusIcon />
          {t('Record my first night')}
        </a>
      </div>
      <ul className="st-empty__next list-unstyled">
        <li className="st-card">
          <h3 className="st-empty__h3"><a href={appRoutes.habits} onClick={(e) => followLink(e, appRoutes.habits)}>{t('Note my habits')}</a></h3>
          <p className="mb-0">{t('Caffeine, alcohol, screens, exercise, stress and naps: the basis of your habit score.')}</p>
        </li>
        <li className="st-card">
          <h3 className="st-empty__h3"><a href={appRoutes.articles} onClick={(e) => followLink(e, appRoutes.articles)}>{t('Read the articles')}</a></h3>
          <p className="mb-0">{t('Articles to understand sleep and improve your nights.')}</p>
        </li>
        <li className="st-card">
          <h3 className="st-empty__h3"><a href={appRoutes.equipment}>{t('Discover the equipment')}</a></h3>
          <p className="mb-0">{t('Our selection of products for better sleep.')}</p>
        </li>
      </ul>
    </section>
  )
}

function Content({ data, liveMessage }: { data: DashboardData; liveMessage: string }) {
  const i18n = useI18n()
  const { t, duration, nights, number, dayLong, dayShort, clock, lang } = i18n
  // Veille du coucher : « 3 déc. », comme bed.ToString("d MMM") dans la vue Razor
  const dayMonth = (iso: string) => `${Number(iso.slice(8, 10))} ${new Intl.DateTimeFormat(lang, { month: 'short', timeZone: 'UTC' }).format(new Date(`${iso.slice(0, 10)}T00:00:00Z`))}`
  const latest = data.latestScore
  const summary = data.summary
  const hasPeriodNights = summary.nights > 0
  const target = duration(data.targetSleepMinutes)
  const noNight = t('No night in the last {0} days.', data.period)
  const scoreTrend = data.scoreTrend ?? data.nights.map(n => ({ date: n.date, sleepScore: n.totalScore, habitScore: null }))
  const hasHabitScores = scoreTrend.some(n => n.habitScore !== null)
  const [expandedTables, setExpandedTables] = useState({ duration: false, trend: false, routine: false })

  function toggleTable(table: keyof typeof expandedTables) {
    setExpandedTables((previous) => ({ ...previous, [table]: !previous[table] }))
  }

  const habitToggleRef = useRef<HTMLInputElement>(null)

  const durationRef = useRef<HTMLCanvasElement>(null)
  const scoreRef = useRef<HTMLCanvasElement>(null)
  const routineRef = useRef<HTMLCanvasElement>(null)

  // Animation des graphiques : seulement à l'arrivée de nouvelles données, pas au redessin (langue, thème)
  const chartAnimation = useEffectEvent(useChartAnimation(data))

  // Graphiques : reconstruits quand les données, la langue ou le thème (data-bs-theme) changent
  useEffect(() => {
    let destroy = buildCharts({ duration: durationRef.current, score: scoreRef.current, routine: routineRef.current }, data, i18n, habitToggleRef.current?.checked ?? true, chartAnimation())
    const observer = new MutationObserver(() => {
      destroy()
      destroy = buildCharts({ duration: durationRef.current, score: scoreRef.current, routine: routineRef.current }, data, i18n, habitToggleRef.current?.checked ?? true, chartAnimation())
    })
    observer.observe(document.documentElement, { attributes: true, attributeFilter: ['data-bs-theme'] })
    return () => {
      observer.disconnect()
      destroy()
    }
  }, [data, i18n])

  const gap = summary.averageGapMinutes ?? 0
  const parts = latest
    ? [
        { key: 'duration', label: t('Duration'), value: latest.durationScore, max: 40 },
        { key: 'quality', label: t('Quality'), value: latest.qualityScore, max: 30 },
        { key: 'routine', label: t('Routine'), value: latest.routineScore, max: 30 },
      ]
    : []

  return (
    <>
      {/* ===================== INDICATEURS ===================== */}
      <section className="st-kpis" aria-label={t('Key figures')}>
        <div className="st-card st-kpi">
          <h2 className="st-kpi__label">{t('Sleep Score')}</h2>
          {latest ? (
            <>
              <p className="st-kpi__value">{latest.totalScore}<small>/100</small></p>
              <p className="st-kpi__sub">{t('Night of {0}.', dayLong(latest.date))}</p>
            </>
          ) : (
            <>
              <p className="st-kpi__value">—</p>
              <p className="st-kpi__sub">{t('Not calculated yet')}</p>
            </>
          )}
        </div>
        <div className="st-card st-kpi">
          <h2 className="st-kpi__label">{t('Average duration')}</h2>
          {hasPeriodNights && summary.averageSleepMinutes !== null ? (
            <>
              <p className="st-kpi__value">{duration(summary.averageSleepMinutes)}</p>
              <p className="st-kpi__sub">
                {t('Over {0}', nights(summary.nights))} ·{' '}
                {gap < 0
                  ? t('{0} below your goal of {1}', duration(gap), target)
                  : gap > 0
                    ? t('{0} above your goal of {1}', duration(gap), target)
                    : t('Right on your goal of {0}', target)}
              </p>
            </>
          ) : (
            <>
              <p className="st-kpi__value">—</p>
              <p className="st-kpi__sub">{noNight}</p>
            </>
          )}
        </div>
        <div className="st-card st-kpi">
          <h2 className="st-kpi__label">{t('Average quality')}</h2>
          {hasPeriodNights ? (
            <>
              <p className="st-kpi__value">{number(summary.averageQuality)}<small>/10</small></p>
              <p className="st-kpi__sub">{t('Over {0}', nights(summary.nights))}</p>
            </>
          ) : (
            <>
              <p className="st-kpi__value">—</p>
              <p className="st-kpi__sub">{noNight}</p>
            </>
          )}
        </div>
        <div className="st-card st-kpi">
          <h2 className="st-kpi__label">{t('Habit score')}</h2>
          {data.latestHabitScore
            ? <p className="st-kpi__value">{data.latestHabitScore.habitScore}<small>/100</small></p>
            : <p className="st-kpi__value">—</p>}
          <p className="st-kpi__sub">
            <span className="st-chip">{t('Informational')}</span>{' '}
            <a className="st-link" href={appRoutes.habits} onClick={(e) => followLink(e, appRoutes.habits)}>{t('My habits')}</a>
          </p>
        </div>
      </section>

      <div className="st-grid st-grid--4-8 st-chart-pair st-chart-pair--enhanced">
        {/* ===================== DERNIER SCORE ===================== */}
        <section className="st-card st-score" aria-labelledby="st-score-title">
          <h2 className="st-card__title" id="st-score-title">{t('Latest score')}</h2>
          {latest === null ? (
            <p className="st-card__note">{t('Your Sleep Score appears here once it is calculated for a recorded night.')}</p>
          ) : (
            <>
              <div className="st-ring">
                <svg viewBox="0 0 120 120" aria-hidden="true">
                  <circle className="st-ring__track" cx="60" cy="60" r="52" />
                  <circle className="st-ring__value" cx="60" cy="60" r="52" pathLength={100}
                          style={{ strokeDasharray: `${latest.totalScore} 100` }} />
                </svg>
                <p className="st-ring__label">
                  <strong>{latest.totalScore}</strong>
                  <span>{t('out of 100')}</span>
                </p>
              </div>

              <dl className="st-parts">
                {parts.map((part) => (
                  <div className="st-part" key={part.key}>
                    <dt>{part.label}</dt>
                    <dd>
                      <span className="st-part__num">{part.value}<small>/{part.max}</small></span>
                      <span className="st-meter" aria-hidden="true">
                        <span style={{ '--st-meter': `${(part.value * 100) / part.max}%` } as CSSProperties} />
                      </span>
                    </dd>
                    {part.key === 'quality' && latest.subjectivePoints !== null && (
                      <dd className="st-part__detail">
                        {t('Perceived {0}/15 · efficiency {1}/10 · rest {2}/5',
                          number(latest.subjectivePoints), number(latest.efficiencyPoints), number(latest.refreshmentPoints))}
                      </dd>
                    )}
                  </div>
                ))}
              </dl>
              <p className="st-card__note">
                {t('Night of {0}.', dayLong(latest.date))} {t('Routine calculated over {0} days.', data.routineWindowDays)}
              </p>
              <p className="st-card__note st-score__disclaimer">{t('Informational score, not a medical diagnosis.')}</p>
            </>
          )}
          <p className="st-score__updated" role="status">{liveMessage}</p>
        </section>

        {/* ===================== DURÉE ===================== */}
        <section className="st-card st-chart-card" aria-labelledby="st-duration-title">
          <div className="st-card__head">
            <h2 className="st-card__title" id="st-duration-title">{t('Sleep duration')}</h2>
            <span className="st-chip">{t('Goal: {0}', target)}</span>
          </div>
          {hasPeriodNights ? (
            <>
              <div className="st-chart">
                <canvas ref={durationRef} role="img"
                        aria-label={t('Actual sleep time per night, in hours, compared with your goal of {0}.', target)} />
              </div>
              <p className="st-card__note">
                {t('Actual sleep time: time in bed, minus the time to fall asleep and 5 minutes per awakening.')}
              </p>
              <ChartDataToggle chartId="st-duration" expanded={expandedTables.duration}
                               onClick={() => toggleTable('duration')} />
            </>
          ) : (
            <p className="st-card__note">{noNight}</p>
          )}
        </section>
        {hasPeriodNights && (
          <DataTable key={data.period} chartId="st-duration" expanded={expandedTables.duration}
                     caption={t('Actual sleep time, last {0} days', data.period)}
                     columns={[t('Actual sleep time')]}
                     rows={data.nights.map((n) => ({ key: n.id, head: dayLong(n.date), cells: [duration(n.actualSleepMinutes)] }))} />
        )}
      </div>

      {hasPeriodNights && (
        <div className="st-grid st-grid--6-6 st-chart-pair st-chart-pair--enhanced">
          {/* ===================== ÉVOLUTION DU SCORE ===================== */}
          <section className="st-card st-chart-card" aria-labelledby="st-trend-title">
            <div className="st-card__head">
              <h2 className="st-card__title" id="st-trend-title">{t('Score trend')}</h2>
              {summary.averageScore !== null && <span className="st-chip">{t('Average: {0}/100', summary.averageScore)}</span>}
            </div>
            <div className="d-flex flex-wrap align-items-center column-gap-3 row-gap-1 mb-2 small">
              <span className="d-inline-flex align-items-center gap-2">
                <span className="st-score-key" aria-hidden="true" />{t('Sleep Score')}
              </span>
              {hasHabitScores && (
                <label className="d-inline-flex flex-wrap align-items-center gap-2">
                  <input className="form-check-input st-score-toggle mt-0" type="checkbox" ref={habitToggleRef} defaultChecked
                         aria-controls="st-chart-score" onChange={(event) => setHabitSeriesVisible(scoreRef.current, event.currentTarget.checked)} />
                  <span className="st-score-key st-score-key--habit" aria-hidden="true" />
                  <span>{t("Previous day's Habit Score")}</span>
                </label>
              )}
            </div>
            <div className="st-chart">
              <canvas ref={scoreRef} id="st-chart-score" role="img" aria-label={t('Scores out of 100 by wake-up date.')} />
            </div>
            <ChartDataToggle chartId="st-trend" expanded={expandedTables.trend}
                             onClick={() => toggleTable('trend')} />
          </section>

          <DataTable key={`trend-${data.period}`} chartId="st-trend" expanded={expandedTables.trend}
                     caption={t('Scores by wake-up date, last {0} days', data.period)}
                     dateHeading={t('Wake-up date')} columns={[t('Sleep Score'), t("Previous day's Habit Score")]}
                     rows={scoreTrend.map((point) => ({
                       key: point.date, head: dayLong(point.date),
                       cells: [point.sleepScore === null ? '—' : `${point.sleepScore}/100`,
                               point.habitScore === null ? '—' : `${point.habitScore}/100`],
                     }))} />

          {/* ===================== RÉGULARITÉ ===================== */}
          <section className="st-card st-chart-card" aria-labelledby="st-routine-title">
            <div className="st-card__head">
              <h2 className="st-card__title" id="st-routine-title">{t('Bedtime and wake-up times')}</h2>
              <span className="st-chip">
                {t('Variation: bedtime ± {0} min · wake-up ± {1} min', summary.bedtimeStdDevMinutes ?? 0, summary.wakeTimeStdDevMinutes ?? 0)}
              </span>
            </div>
            <div className="st-chart">
              <canvas ref={routineRef} role="img" aria-label={t('Bedtime and wake-up time of each night.')} />
            </div>
            <p className="st-card__note">
              {t('Shaded areas: average bedtime and wake-up time, plus or minus the standard deviation. The narrower they are, the more regular your routine.')}
            </p>
            <ChartDataToggle chartId="st-routine" expanded={expandedTables.routine}
                             onClick={() => toggleTable('routine')} />
          </section>

          <DataTable key={`routine-${data.period}`} chartId="st-routine" expanded={expandedTables.routine}
                     caption={t('Bedtime and wake-up times, last {0} days', data.period)}
                     columns={[t('Bedtime'), t('Wake-up time')]}
                     rows={data.nights.map((n) => ({ key: n.id, head: dayLong(n.date), cells: [clock(n.bedtime), clock(n.wakeTime)] }))} />
        </div>
      )}

      <Streaks data={data} />

      <div className="st-grid st-grid--8-4">
        {/* ===================== DERNIÈRES NUITS ===================== */}
        <section className="st-card" aria-labelledby="st-history-title">
          <div className="st-card__head">
            <h2 className="st-card__title" id="st-history-title">{t('Recent nights')}</h2>
            <a className="st-link" href={appRoutes.tracking} onClick={(e) => followLink(e, appRoutes.tracking)}>
              {t('See the full history')}
            </a>
          </div>
          <ul className="st-nights list-unstyled">
            {data.recentNights.map((night) => {
              const wakeDate = localDate(night.displayWakeTime, night.date)
              const bedtimeDate = localDate(night.displayBedtime, wakeDate)
              const bedtime = (bedtimeDate === wakeDate ? '' : dayMonth(bedtimeDate) + ' · ') + clock(night.bedtime)
              return (
                <li className="st-night" key={night.id}>
                  <a href={appRoutes.editNight(night.id)} onClick={(e) => followLink(e, appRoutes.editNight(night.id))}
                     aria-label={t('Edit the night of {0}', dayLong(wakeDate))}>
                    <span className="st-night__date">{dayShort(wakeDate)}</span>
                    <span className="st-night__time">{bedtime} → {clock(night.wakeTime)}</span>
                    <span className="st-night__dur">{duration(night.actualSleepMinutes)}</span>
                    <span className="st-night__q">{t('Quality {0}/10', night.qualityRating)}</span>
                    <span className="st-night__score">{night.totalScore ?? '—'}</span>
                  </a>
                </li>
              )
            })}
          </ul>
        </section>

        <div className="st-dash__side">
          {/* ===================== OBJECTIFS ===================== */}
          <section className="st-card" aria-labelledby="st-goals-title">
            <h2 className="st-card__title" id="st-goals-title">{t('My goals')}</h2>
            <dl className="st-goals">
              <div><dt>{t('Target duration')}</dt><dd>{t('{0} per night', target)}</dd></div>
            </dl>
            {data.goal && (
              <figure className="st-goal-quote">
                <figcaption>{t('Personal goal')}</figcaption>
                <blockquote className="mb-0">{data.goal}</blockquote>
              </figure>
            )}
          </section>

          {/* ===================== CRÉDITS ===================== */}
          {/* Liens « Générer un rapport » et « Acheter des crédits » : à ajouter avec les pages des issues #20 et #36 */}
          <section className="st-card st-credits" aria-labelledby="st-credits-title">
            <h2 className="st-card__title" id="st-credits-title">{t('My credits')}</h2>
            <p className="st-credits__value">
              {data.creditBalance === 1 ? t('{0} credit', data.creditBalance) : t('{0} credits', data.creditBalance)}
            </p>
            {/* Mêmes raccourcis que la vue Razor, vers les écrans React */}
            <p className="st-card__note mb-0">
              <a className="st-link" href={appRoutes.reports} onClick={(e) => followLink(e, appRoutes.reports)}>{t('Generate a report (1 credit)')}</a>{' '}
              <a className="st-link" href={appRoutes.credits} onClick={(e) => followLink(e, appRoutes.credits)}>{t('Buy 30 credits (US$10)')}</a>
            </p>
          </section>
        </div>
      </div>

      {/* ===================== EXPÉRIENCES PERSONNELLES (évolution #56) ===================== */}
      <Experiments refreshKey={data} />
    </>
  )
}

/** Série de saisie et défis de régularité (évolution #53) : mêmes textes et classes que la vue Razor. */
function Streaks({ data }: { data: DashboardData }) {
  const { t, clock } = useI18n()
  const { streak, challenges } = data
  const texts = {
    bedtime: {
      title: t('Regular bedtime'),
      text: (goal: number) => t('In bed within {0} min of your usual bedtime, {1} nights out of the last {2} days.',
        challenges.toleranceMinutes, goal, challenges.windowDays),
      count: (progress: number, goal: number) => t('{0}/{1} nights', progress, goal),
    },
    wake: {
      title: t('Regular wake-up'),
      text: (goal: number) => t('Up within {0} min of your usual wake-up time, {1} mornings out of the last {2} days.',
        challenges.toleranceMinutes, goal, challenges.windowDays),
      count: (progress: number, goal: number) => t('{0}/{1} mornings', progress, goal),
    },
    weekend: {
      title: t('Steady weekend'),
      text: () => t('Up within {0} min of your usual wake-up time on Saturday and Sunday.', challenges.toleranceMinutes),
      count: (progress: number, goal: number) => t('{0}/{1} mornings', progress, goal),
    },
  }

  return (
    <section className="st-card st-streaks" aria-labelledby="st-streaks-title">
      <h2 className="st-card__title" id="st-streaks-title">{t('Streak and routine challenges')}</h2>
      <div className="st-streaks__body">
        <div className="st-streak">
          <h3 className="st-streaks__h3">{t('Current streak')}</h3>
          <p className="st-streak__value">
            <strong>{streak.current}</strong>
            <span>{streak.current === 1 ? t('consecutive day') : t('consecutive days')}</span>
          </p>
          <p className="st-streak__note">
            {streak.current === 0 ? t('No streak in progress. Record a night to start one.')
              : streak.recordedToday ? t("Today's night is recorded.")
              : t("Record today's night to keep it going.")}
          </p>
          {streak.best > 0 && (
            <p className="st-streak__best">
              {t('Best: {0}', streak.best === 1 ? t('{0} day', 1) : t('{0} days', streak.best))}
            </p>
          )}
        </div>

        <div className="st-challenges">
          <h3 className="st-streaks__h3">{t("This week's challenges")}</h3>
          {!challenges.ready && (
            <p className="st-challenges__wait">
              {t('Record at least {0} nights over the last {1} days to start the challenges.',
                challenges.minimumNights, challenges.referenceDays)}
            </p>
          )}
          <ul className="st-challenges__list list-unstyled" role="list">
            {challenges.items.map((c) => {
              const text = texts[c.key] ?? texts.weekend
              const pct = c.goal > 0 ? Math.min(100, Math.max(0, Math.round((c.progress * 1000) / c.goal) / 10)) : 0
              return (
                <li className="st-challenge" key={c.key}>
                  <div className="st-challenge__head">
                    <h4 className="st-challenge__title">{text.title}</h4>
                    {c.completed && <span className="st-chip st-chip--done">{t('Achieved')}</span>}
                  </div>
                  <p className="st-challenge__text">{text.text(c.goal)}</p>
                  <div className="st-challenge__progress">
                    <span className="st-meter" aria-hidden="true">
                      <span style={{ '--st-meter': `${pct}%` } as CSSProperties} />
                    </span>
                    <span className="st-challenge__count">{text.count(c.progress, c.goal)}</span>
                  </div>
                  {c.reference && <p className="st-challenge__usual">{t('Usual time: {0}', clock(c.reference))}</p>}
                </li>
              )
            })}
          </ul>
        </div>
      </div>
      <p className="st-card__note mb-0">
        {t('Usual time: average of the last {0} days. These challenges help you keep a steady rhythm; they are not medical advice.',
          challenges.referenceDays)}
      </p>
    </section>
  )
}

function ChartDataToggle({ chartId, expanded, onClick }: {
  chartId: string
  expanded: boolean
  onClick: () => void
}) {
  const { t } = useI18n()
  return (
    <div className="st-chart-pair__actions mt-auto pt-3">
      <button className="btn btn-st-ghost" type="button" id={`${chartId}-toggle`}
              aria-controls={`${chartId}-data`} aria-describedby={`${chartId}-title`}
              aria-expanded={expanded} onClick={onClick}>
        {t(expanded ? 'Hide the data' : 'Show the data')}
      </button>
    </div>
  )
}

/** Tableau accessible associé au graphique, sur une rangée dédiée. */
function DataTable({ chartId, expanded, caption, columns, rows, dateHeading }: {
  chartId: string
  expanded: boolean
  caption: string
  columns: string[]
  dateHeading?: string
  rows: Array<{ key: number | string; head: string; cells: string[] }>
}) {
  const { t } = useI18n()
  const pageSize = 10
  const { page, pageCount, offset, setPage } = usePagination(rows.length, pageSize)
  return (
    <section className="st-card st-data st-chart-pair__table" id={`${chartId}-data`}
             aria-labelledby={`${chartId}-title`} hidden={!expanded}>
      <Pagination page={page} pageCount={pageCount} setPage={setPage} />
      <div className="table-responsive">
        <table className="table table-sm st-data__table">
          <caption>{caption}</caption>
          <thead>
            <tr>
              <th scope="col">{dateHeading ?? t('Night')}</th>
              {columns.map((c) => <th scope="col" key={c}>{c}</th>)}
            </tr>
          </thead>
          <tbody>
            {rows.slice(offset, offset + pageSize).map((row) => (
              <tr key={row.key}>
                <th scope="row">{row.head}</th>
                {row.cells.map((cell, i) => <td key={i}>{cell}</td>)}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  )
}
