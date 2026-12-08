// src/profile/AccountPassword.tsx — « Mot de passe » du compte dans le client React (issue #86), mêmes textes, classes et
// règles que Manage/ChangePassword : les mots de passe ne sont jamais réaffichés après une erreur, la session est gardée.
import { useEffect, useState, type FormEvent } from 'react'
import { changePassword, getPasswordState } from '../api/accountSettings'
import { ApiError } from '../api/apiFetch'
import { useI18n } from '../i18n/context'
import { DelayedLoading } from '../shell/DelayedLoading'
import AccountNav from './AccountNav'
import { useProfileStyles } from './common'
import PasswordField from './PasswordField'

const empty = { currentPassword: '', newPassword: '', confirmPassword: '' }

export default function AccountPassword() {
  useProfileStyles()
  const { t } = useI18n()
  // Compte sans mot de passe (connexion externe) : rien à changer, comme la page Identity
  const [hasPassword, setHasPassword] = useState<boolean | null>(null)
  const [form, setForm] = useState(empty)
  const [saving, setSaving] = useState(false)
  const [changed, setChanged] = useState(false)
  const [failed, setFailed] = useState(false)
  const [errors, setErrors] = useState<Record<string, string[]>>({})

  useEffect(() => {
    let active = true
    getPasswordState()
      .then(() => { if (active) setHasPassword(true) })
      .catch(() => { if (active) setHasPassword(false) })
    return () => { active = false }
  }, [])

  const update = (key: keyof typeof empty, value: string) => {
    setForm((current) => ({ ...current, [key]: value }))
    setChanged(false)
  }

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setSaving(true)
    setChanged(false)
    setFailed(false)
    setErrors({})
    try {
      await changePassword(form)
      setChanged(true)
    } catch (error) {
      setFailed(true)
      if (error instanceof ApiError) setErrors(error.fieldErrors)
    } finally {
      setForm(empty)
      setSaving(false)
    }
  }

  return (
    <div className="container-xxl st-account">
      <header className="st-account__head">
        <h1 className="st-account__title">{t('My account')}</h1>
        <p className="st-account__sub">{t('Your profile, your password and your personal data.')}</p>
      </header>
      <div className="row g-4">
        <AccountNav current="password" />
        <div className="col-12 col-lg-9 col-xl-7 st-auth st-account__panel">
          <section className="st-account__card" aria-labelledby="st-password-title">
            <h2 className="st-account__card-title" id="st-password-title">{t('Change my password')}</h2>
            <p className="st-auth__text">{t('You stay signed in on this device after the change.')}</p>

            <DelayedLoading active={hasPassword === null} className="st-help" />
            {changed && <p className="st-status" role="status">{t('Your password has been changed.')}</p>}
            {failed && <p className="st-status st-status--error" role="alert">{t('Your password was not changed. Check the fields marked below.')}</p>}

            {hasPassword && (
              <form onSubmit={(event) => { void submit(event) }} noValidate>
                <PasswordField id="st-old" label={t('Current password')} autoComplete="current-password"
                               value={form.currentPassword} onChange={(v) => update('currentPassword', v)}
                               error={errors.currentPassword?.[0]} />
                <PasswordField id="st-new" label={t('New password')} autoComplete="new-password"
                               value={form.newPassword} onChange={(v) => update('newPassword', v)}
                               help={t('At least 8 characters, with an uppercase letter, a lowercase letter, a digit and a symbol.')}
                               error={errors.newPassword?.[0]} />
                <PasswordField id="st-confirm" label={t('Confirm the new password')} autoComplete="new-password"
                               value={form.confirmPassword} onChange={(v) => update('confirmPassword', v)}
                               error={errors.confirmPassword?.[0]} />
                <div className="st-account__actions">
                  <button type="submit" className="btn btn-st" disabled={saving}>{saving ? t('Saving…') : t('Change my password')}</button>
                </div>
              </form>
            )}
          </section>
        </div>
      </div>
    </div>
  )
}
