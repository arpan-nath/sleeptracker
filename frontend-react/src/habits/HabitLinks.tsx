// src/habits/HabitLinks.tsx — carte « Vos habitudes et votre score » (évolution #55), mêmes classes et textes que
// la carte de Views/Habits/Index.cshtml. Chiffres et texte sans IA viennent de /api/habit-links ; la formulation par
// l'IA (ou de démonstration) est demandée ensuite et remplace le texte seulement si elle arrive. Aucun vert ni rouge.
import { useEffect, useRef, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import {
  getHabitLinks, getHabitLinksNarrative, type HabitLink, type HabitLinksNarrative, type HabitLinksResponse,
} from '../api/habitLinks'
import { useI18n, type I18n } from '../i18n/context'
import { DelayedLoading } from '../shell/DelayedLoading'

type State =
  | { status: 'loading'; retrying?: boolean }
  | { status: 'error' }
  | { status: 'ready'; data: HabitLinksResponse; narrative: HabitLinksNarrative | null }

/** Libellé de l'habitude avec son seuil, comme HabitLinksText.Label côté serveur. */
function label(link: HabitLink, { t, lang }: I18n): string {
  switch (link.key) {
    case 'late-caffeine': {
      const [hours, minutes] = link.threshold.split(':').map(Number)
      const time = new Intl.DateTimeFormat(lang, { hour: 'numeric', minute: '2-digit', timeZone: 'UTC' })
        .format(Date.UTC(2000, 0, 1, hours, minutes))
      return t('Caffeine after {0}', time)
    }
    case 'alcohol': return t('Alcohol (1 drink or more)')
    case 'screens': return t('Screens {0} min or more before bed', link.threshold)
    case 'exercise': return t('Exercise {0} min or more', link.threshold)
    case 'high-stress': return t('Stress {0}/10 or more', link.threshold)
    case 'long-nap': return t('Nap over {0} min', link.threshold)
  }
}

/** @param version change après chaque enregistrement ou suppression de journée : les chiffres sont relus. */
export default function HabitLinks({ version }: { version: number }) {
  const i18n = useI18n()
  const { t, lang, nights, number } = i18n
  const [state, setState] = useState<State>({ status: 'loading' })
  const [retry, setRetry] = useState(0)
  const titleRef = useRef<HTMLHeadingElement>(null)

  // Le texte dépend de la langue (?lang=) : relu aussi quand elle change.
  useEffect(() => {
    let current = true
    getHabitLinks(lang)
      .then((data) => {
        if (!current) return
        setState({ status: 'ready', data, narrative: null })
        if (!data.canFormulate || data.text === null) return
        getHabitLinksNarrative(lang)
          .then((narrative) => {
            if (current && narrative && narrative.source !== 'fallback')
              setState((s) => (s.status === 'ready' && s.data === data ? { ...s, narrative } : s))
          })
          .catch(() => { /* texte sans IA gardé */ })
      })
      .catch((error: unknown) => {
        if (!current) return
        console.warn('Liens habitudes → score indisponibles', error instanceof ApiError ? error.status : error)
        // Les anciens chiffres ne sont pas gardés : ils pourraient ne plus correspondre aux journées ou à la langue.
        setState({ status: 'error' })
      })
    return () => { current = false }
  }, [version, lang, retry])

  if (state.status === 'loading' && !state.retrying) return null

  if (state.status !== 'ready') {
    return (
      <section className="st-card st-links" id="st-links" aria-labelledby="st-links-title">
        <div className="st-card__head">
          <h2 ref={titleRef} className="st-card__title" id="st-links-title" tabIndex={-1}>{t('Habits and your score')}</h2>
        </div>
        {state.status === 'loading' ? (
          <DelayedLoading active className="st-links__why" />
        ) : (
          <div role="alert">
            <p className="st-links__why">
              {t('The link with your score could not be loaded. Your habits are still saved.')}
            </p>
            <button type="button" className="btn btn-st-ghost"
                    onClick={() => {
                      setState({ status: 'loading', retrying: true })
                      setRetry((n) => n + 1)
                      titleRef.current?.focus()
                    }}>
              {t('Try again')}
            </button>
          </div>
        )}
      </section>
    )
  }

  const { links, text } = state.data
  const comparable = links.habits.filter((h) => h.status !== 'insufficient')
  const pending = links.habits.filter((h) => h.status === 'insufficient')
  const points = (value: number | null) => number(value === null ? null : Math.abs(value))
  // Moyennes toujours à une décimale, comme HabitLinksText.Score (« 74,0 » à côté de « 69,4 »)
  const oneDecimal = new Intl.NumberFormat(lang, { minimumFractionDigits: 1, maximumFractionDigits: 1 })
  const score = (value: number | null) => (value === null ? '—' : oneDecimal.format(value))
  const percent = (value: number | null) => `${value ?? 0}%`

  return (
    <section className="st-card st-links" id="st-links" aria-labelledby="st-links-title">
      <div className="st-card__head">
        <h2 ref={titleRef} className="st-card__title" id="st-links-title" tabIndex={-1}>{t('Habits and your score')}</h2>
        <span className="st-chip">{t('Last {0} days', links.windowDays)}</span>
      </div>

      {comparable.length > 0 ? (
        <>
          <div className="st-links__summary">
            <p className="st-links__text">{state.narrative?.text ?? text}</p>
            {state.narrative && (
              <p className="st-links__source">
                {state.narrative.source === 'ai'
                  ? t('Worded by AI from your averages only.')
                  : t('Demo text: no AI provider is configured yet.')}
              </p>
            )}
          </div>
          <ul className="st-links__list list-unstyled" role="list">
            {comparable.map((link) => (
              <li className="st-link-row" key={link.key}>
                <div className="st-link-row__head">
                  <h3 className="st-link-row__label">{label(link, i18n)}</h3>
                  <span className="st-link-row__diff">
                    {link.status === 'higher' ? t('{0} points higher', points(link.difference))
                      : link.status === 'lower' ? t('{0} points lower', points(link.difference))
                        : t('No clear difference')}
                  </span>
                </div>
                <dl className="st-link-row__figures">
                  <div className="st-link-row__side st-link-row__side--with">
                    <dt>{t('With this habit')}</dt>
                    <dd>
                      <span className="st-link-row__value">
                        <strong>{score(link.averageWith)}<small>/100</small></strong> · {nights(link.nightsWith)}
                      </span>
                      <span className="st-meter" aria-hidden="true">
                        <span style={{ '--st-meter': percent(link.averageWith) } as React.CSSProperties} />
                      </span>
                    </dd>
                  </div>
                  <div className="st-link-row__side">
                    <dt>{t('Without')}</dt>
                    <dd>
                      <span className="st-link-row__value">
                        <strong>{score(link.averageWithout)}<small>/100</small></strong> · {nights(link.nightsWithout)}
                      </span>
                      <span className="st-meter" aria-hidden="true">
                        <span style={{ '--st-meter': percent(link.averageWithout) } as React.CSSProperties} />
                      </span>
                    </dd>
                  </div>
                </dl>
              </li>
            ))}
          </ul>
        </>
      ) : (
        <p className="st-links__empty-title">{t('Not enough nights to compare yet')}</p>
      )}

      {pending.length > 0 && (
        <div className="st-links__pending">
          <p className="st-links__why">
            {t('To compare a habit, you need at least {0} nights with it and {0} without over the last {1} days, each preceded by a habits day.',
              links.minimumNightsPerSide, links.windowDays)}
            {comparable.length === 0 && <> {t('Nights with a habits day: {0}.', links.pairedNights)}</>}
          </p>
          <ul className="st-links__pending-list list-unstyled" role="list">
            {pending.map((link) => (
              <li key={link.key}>
                <span className="st-links__pending-label">{label(link, i18n)}</span>
                <span className="st-links__pending-count">{t('{0} with · {1} without', link.nightsWith, link.nightsWithout)}</span>
              </li>
            ))}
          </ul>
        </div>
      )}

      <p className="st-card__note st-links__note">
        {t('Each habits day is compared with the Sleep Score of the night that follows it, dated the next day.')}{' '}
        <strong>{t('This is an association observed in your own entries, not a cause or a medical diagnosis.')}</strong>
      </p>
    </section>
  )
}
