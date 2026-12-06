// src/profile/PasswordField.tsx — champ mot de passe avec bouton « Afficher le mot de passe », comme _PasswordToggle.cshtml :
// nom accessible fixe, état porté par aria-pressed ; erreur liée au champ (aria-describedby).
import { useState } from 'react'
import { useI18n } from '../i18n/context'

export default function PasswordField({ id, label, value, onChange, autoComplete, error, help }: {
  id: string
  label: string
  value: string
  onChange: (value: string) => void
  autoComplete: 'current-password' | 'new-password'
  error?: string
  help?: string
}) {
  const { t } = useI18n()
  const [visible, setVisible] = useState(false)
  const describedBy = [help ? `${id}-help` : null, error ? `${id}-error` : null].filter(Boolean).join(' ') || undefined
  return (
    <div className="st-field">
      <label className="form-label" htmlFor={id}>{label}</label>
      <div className="st-password">
        <input className="form-control" id={id} type={visible ? 'text' : 'password'} autoComplete={autoComplete} required
               value={value} onChange={(e) => onChange(e.target.value)}
               aria-invalid={error ? 'true' : undefined} aria-describedby={describedBy} />
        <button type="button" className="st-password__toggle" aria-pressed={visible} onClick={() => setVisible((v) => !v)}>
          {visible ? (
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M17.94 17.94A10.1 10.1 0 0 1 12 19c-6.5 0-10-7-10-7a18.4 18.4 0 0 1 5.06-5.94" />
              <path d="M9.9 4.24A9.1 9.1 0 0 1 12 4c6.5 0 10 7 10 7a18.5 18.5 0 0 1-2.16 3.19" />
              <path d="M14.12 14.12a3 3 0 1 1-4.24-4.24" /><path d="M2 2l20 20" />
            </svg>
          ) : (
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z" /><circle cx="12" cy="12" r="3" />
            </svg>
          )}
          <span className="visually-hidden">{t('Show password')}</span>
        </button>
      </div>
      {help && <p className="st-help" id={`${id}-help`}>{help}</p>}
      {error && <p className="st-error" id={`${id}-error`}>{error}</p>}
    </div>
  )
}
