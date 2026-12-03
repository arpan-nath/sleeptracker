// src/dashboard/Experiments.tsx — carte « Expériences personnelles » du tableau de bord React (évolution #56) :
// mêmes contenus, classes et textes que la carte Razor (Views/Shared/Components/Experiments/Default.cshtml),
// à partir de /api/experiments. Aucun calcul : moyennes, écart et nuits viennent du serveur.
// Simple comparaison de moyennes : jamais présentée comme une cause ni comme un avis médical.
import { useCallback, useEffect, useRef, useState, type CSSProperties } from 'react'
import { ApiError } from '../api/apiFetch'
import {
  experimentTexts,
  getExperiments,
  startExperiment,
  stopExperiment,
  type CurrentExperiment,
  type Experiments as ExperimentsData,
} from '../api/experiments'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink } from '../router'

/**
 * refreshKey : change à chaque rechargement du tableau de bord (nouvelle nuit, score recalculé en direct) ;
 * la comparaison est alors relue. onlyIfStarted : tableau de bord vide (aucune nuit), la carte n'apparaît que si une
 * expérience existe, pour pouvoir l'arrêter.
 */
export default function Experiments({ refreshKey, onlyIfStarted = false }: { refreshKey: unknown; onlyIfStarted?: boolean }) {
  const { t } = useI18n()
  const [data, setData] = useState<ExperimentsData | null>(null)
  const [failed, setFailed] = useState(false)
  const [retrying, setRetrying] = useState(false)
  const [busy, setBusy] = useState(false)
  const [status, setStatus] = useState<MessageKey | null>(null)
  const titleRef = useRef<HTMLHeadingElement>(null)
  // Numéro de la dernière requête : une réponse plus ancienne n'écrase jamais l'état. Tant qu'une action POST est en
  // vol (acting), les relectures déclenchées par refreshKey sont différées (pendingRefresh) et jouées après le POST.
  const latest = useRef(0)
  const acting = useRef(false)
  const pendingRefresh = useRef(false)
  const focusTitleOnLoad = useRef(false)

  const read = useCallback(() => {
    if (acting.current) {
      pendingRefresh.current = true
      return
    }
    const request = ++latest.current
    getExperiments()
      .then((next) => {
        if (request !== latest.current) return
        setData(next)
        setFailed(false)
        setRetrying(false)
        if (focusTitleOnLoad.current) {
          focusTitleOnLoad.current = false
          window.requestAnimationFrame(() => titleRef.current?.focus())
        }
      })
      .catch((error: unknown) => {
        if (request !== latest.current) return
        console.warn('Expériences indisponibles', error instanceof ApiError ? error.status : error)
        focusTitleOnLoad.current = false
        setFailed(true)
        setRetrying(false)
      })
  }, [])

  // Une requête remplacée n'est pas annulée (même principe que le tableau de bord) : sa réponse est ignorée
  useEffect(() => { read() }, [read, refreshKey])

  // Après « Commencer » ou « Arrêter », le bouton cliqué disparaît : le focus revient au titre de la carte
  const act = async (action: () => Promise<ExperimentsData>, success: MessageKey) => {
    if (acting.current) return
    acting.current = true
    pendingRefresh.current = false
    setBusy(true)
    setStatus(null)
    const request = ++latest.current
    let resync = false
    try {
      const next = await action()
      if (request === latest.current) {
        setData(next)
        setStatus(success)
      }
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) setStatus('An experiment is already in progress. Stop it before starting another one.')
      else if (error instanceof ApiError && error.status === 404) setStatus('This experiment is no longer in progress.')
      else if (error instanceof ApiError && error.status === 422) setStatus('This experiment does not exist.')
      else setStatus('The server could not be reached. Check your connection, then try again.')
      // L'état a pu changer dans un autre onglet : on le relit dès que l'action est terminée
      resync = true
    } finally {
      acting.current = false
      setBusy(false)
      titleRef.current?.focus()
      if (resync || pendingRefresh.current) {
        pendingRefresh.current = false
        read()
      }
    }
  }

  if (!data) {
    if (!failed || onlyIfStarted) return null
    // Chargement en échec : la section reste montée pendant la nouvelle tentative pour ne pas perdre le focus clavier
    return (
      <section className="st-card st-exp" aria-labelledby="st-exp-title">
        <h2 className="st-card__title" id="st-exp-title">{t('Personal experiments')}</h2>
        <div role="alert">
          <p className="st-card__note">{t('Your experiments could not be loaded. Check your connection, then try again.')}</p>
          <button type="button" className="btn btn-st-ghost st-exp__retry" disabled={retrying}
                  onClick={() => { focusTitleOnLoad.current = true; setRetrying(true); read() }}>
            {t('Try again')}
          </button>
        </div>
      </section>
    )
  }
  if (onlyIfStarted && !data.current) return null

  const current = data.current
  const running = current?.status === 'InProgress'
  const statusLabel: Record<CurrentExperiment['status'], MessageKey> = {
    InProgress: 'In progress',
    Completed: 'Completed',
    Stopped: 'Stopped',
  }

  return (
    <section className="st-card st-exp" id="st-exp" aria-labelledby="st-exp-title">
      <div className="st-card__head">
        <h2 className="st-card__title" id="st-exp-title" ref={titleRef} tabIndex={-1}>{t('Personal experiments')}</h2>
        {current && <span className="st-chip">{t(statusLabel[current.status])}</span>}
      </div>

      {/* Région toujours présente (vide et masquée par CSS) : les lecteurs d'écran annoncent le texte qui y arrive */}
      <p className="st-exp__status" role="status">{status ? t(status) : ''}</p>

      {current && <Current experiment={current} minimumNights={data.minimumNights} running={running} busy={busy}
                           onStop={() => act(() => stopExperiment(current.key, current.startDate),
                             'Experiment stopped. The comparison covers the nights before the stop.')} />}

      {!running && (
        <div className="st-exp__choose">
          <h3 className="st-exp__h3">{current ? t('Start another experiment') : t('Choose an experiment')}</h3>
          <p className="st-exp__intro">
            {t('Change one habit for 7 nights: your average Sleep Score during the experiment is compared with the {0} days before.', data.referenceDays)}
          </p>
          <ul className="st-exp__list list-unstyled">
            {data.catalog.map((experiment) => {
              const texts = experimentTexts[experiment.key]
              if (!texts) return null
              return (
                <li className="st-exp__item" key={experiment.key}>
                  <h4 className="st-exp__item-title">{t(texts.title)}</h4>
                  <p className="st-exp__item-rule">{t(texts.description)}</p>
                  {/* Nom accessible complet (quatre boutons « Commencer ») qui contient le texte visible (WCAG 2.5.3) */}
                  <button type="button" className="btn btn-st-ghost st-exp__start" disabled={busy}
                          aria-label={t('Start the experiment “{0}”', t(texts.title))}
                          onClick={() => act(() => startExperiment(experiment.key), 'Experiment started. Your first night counts from tonight.')}>
                    {t('Start')}
                  </button>
                </li>
              )
            })}
          </ul>
        </div>
      )}
    </section>
  )
}

function Current({ experiment, minimumNights, running, busy, onStop }: {
  experiment: CurrentExperiment
  minimumNights: number
  running: boolean
  busy: boolean
  onStop: () => void
}) {
  const { t, nights, dayLong, dayShort } = useI18n()
  const texts = experimentTexts[experiment.key]
  const { before, during } = experiment
  const duringEmpty = during.to < during.from // dates ISO : l'ordre alphabétique est l'ordre des jours

  let progress: string
  if (experiment.status === 'InProgress' && experiment.nightsElapsed === 0)
    progress = t('Starts tonight: first night on {0}.', dayLong(experiment.firstNight))
  else if (experiment.status === 'InProgress')
    progress = t('Night {0} of {1} · last night on {2}.', experiment.nightsElapsed, experiment.durationNights, dayLong(experiment.lastNight))
  else if (experiment.status === 'Completed')
    progress = t('Completed on {0}.', dayLong(experiment.lastNight))
  else if (experiment.nightsElapsed === 0)
    progress = t('Stopped on {0}, before the first night.', dayLong(experiment.stoppedOn ?? experiment.lastNight))
  else if (experiment.nightsElapsed === 1)
    progress = t('Stopped on {0}, after 1 of {1} nights.', dayLong(experiment.stoppedOn ?? experiment.lastNight), experiment.durationNights)
  else
    progress = t('Stopped on {0}, after {1} of {2} nights.', dayLong(experiment.stoppedOn ?? experiment.lastNight),
      experiment.nightsElapsed, experiment.durationNights)

  let habitsText: string
  if (experiment.habitDays === 1)
    habitsText = experiment.habitDaysFollowed === 1
      ? t('Experiment followed on the 1 day with habits recorded.')
      : t('Experiment not followed on the 1 day with habits recorded.')
  else if (experiment.habitDays > 1 && experiment.habitDaysFollowed === 0)
    habitsText = t('Experiment followed on 0 of {0} days with habits recorded.', experiment.habitDays)
  else if (experiment.habitDays > 1 && experiment.habitDaysFollowed === 1)
    habitsText = t('Experiment followed on 1 of {0} days with habits recorded.', experiment.habitDays)
  else if (experiment.habitDays > 0)
    habitsText = t('Experiment followed on {0} of {1} days with habits recorded.', experiment.habitDaysFollowed, experiment.habitDays)
  else
    habitsText = t('Note your habits each day to see whether the experiment was followed.')

  // Écart signé (« +6 », « −3 ») avec le signe moins typographique, comme la carte Razor
  const points = (value: number) => {
    const signed = value > 0 ? `+${Math.abs(value)}` : value < 0 ? `−${Math.abs(value)}` : '0'
    return Math.abs(value) === 1 ? t('{0} point', signed) : t('{0} points', signed)
  }

  return (
    <div className="st-exp__current">
      <div className="st-exp__about">
        <h3 className="st-exp__name">{texts ? t(texts.title) : experiment.key}</h3>
        {texts && <p className="st-exp__rule">{t(texts.description)}</p>}
        <p className="st-exp__progress">{progress}</p>
        <span className="st-meter st-exp__meter" aria-hidden="true">
          <span style={{ '--st-meter': `${(experiment.nightsElapsed * 100) / experiment.durationNights}%` } as CSSProperties} />
        </span>
        <p className="st-card__note">
          {habitsText}{' '}
          <a className="st-link" href={appRoutes.habits} onClick={(e) => followLink(e, appRoutes.habits)}>{t('My habits')}</a>
        </p>
        {running && (
          <div className="st-exp__stop">
            <button type="button" className="btn btn-st-ghost" disabled={busy} onClick={onStop}>{t('Stop the experiment')}</button>
          </div>
        )}
      </div>

      <div className="st-exp__result">
        <dl className="st-exp__compare">
          <div className="st-exp__cell">
            <dt>{t('Before')}</dt>
            <dd className="st-exp__value">{before.averageScore !== null ? <>{before.averageScore}<small>/100</small></> : '—'}</dd>
            <dd className="st-exp__sub">{nights(before.nights)} · {t('{0} to {1}', dayShort(before.from), dayShort(before.to))}</dd>
          </div>
          <div className="st-exp__cell">
            <dt>{t('During')}</dt>
            <dd className="st-exp__value">{during.averageScore !== null ? <>{during.averageScore}<small>/100</small></> : '—'}</dd>
            <dd className="st-exp__sub">
              {duringEmpty
                ? t('No night yet')
                : `${nights(during.nights)} · ${t('{0} to {1}', dayShort(during.from), dayShort(during.to))}`}
            </dd>
          </div>
          <div className="st-exp__cell st-exp__cell--diff">
            <dt>{t('Difference')}</dt>
            <dd className="st-exp__value">{experiment.difference !== null ? points(experiment.difference) : '—'}</dd>
            <dd className="st-exp__sub">{t('Average Sleep Score')}</dd>
          </div>
        </dl>
        {experiment.difference === null && (
          <p className="st-card__note">
            {t('Not enough nights to compare yet: at least {0} scored nights are needed before and during the experiment.', minimumNights)}
          </p>
        )}
        <p className="st-card__note">
          {t('A simple comparison of averages: other factors can explain the difference. It is not a medical diagnosis.')}
        </p>
      </div>
    </div>
  )
}
