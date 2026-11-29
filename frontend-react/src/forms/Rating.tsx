// src/forms/Rating.tsx — notation de 1 à 10 des formulaires de saisie (qualité, réveil, stress), comme .st-rating
// des vues Razor : boutons radio natifs (flèches du clavier), repères écrits aux extrémités, erreur sous l'échelle.
import { Fragment } from 'react'
import { useI18n } from '../i18n/context'

export default function Rating({ id, name, legend, value, onChange, low, high, error }: {
  /** Préfixe des identifiants : st-<id>-legend, st-<id>-ends, st-<id>-error, st-<id>-1… */
  id: string
  /** Nom du champ JSON de l'API. */
  name: string
  legend: string
  value: number | null
  onChange: (value: number) => void
  low: string
  high: string
  error: string | undefined
}) {
  const { t } = useI18n()
  const describedBy = [`st-${id}-ends`, error ? `st-${id}-error` : null].filter(Boolean).join(' ')
  return (
    <fieldset className="st-rating">
      <legend className="form-label" id={`st-${id}-legend`}>{legend} <span>{t('(1 to 10)')}</span></legend>
      <div className="st-rating__scale" role="radiogroup" aria-labelledby={`st-${id}-legend`} aria-required="true"
           aria-invalid={error ? true : undefined} aria-describedby={describedBy}>
        {Array.from({ length: 10 }, (_, i) => i + 1).map((n) => (
          <Fragment key={n}>
            <input type="radio" name={name} value={n} id={`st-${id}-${n}`} checked={value === n} onChange={() => onChange(n)} />
            <label htmlFor={`st-${id}-${n}`}>{n}</label>
          </Fragment>
        ))}
      </div>
      <p className="st-rating__ends" id={`st-${id}-ends`}>
        <span>{low}</span>
        <span>{high}</span>
      </p>
      {error && <p className="st-error" id={`st-${id}-error`}>{error}</p>}
    </fieldset>
  )
}
