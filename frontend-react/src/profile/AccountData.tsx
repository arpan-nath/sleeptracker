// src/profile/AccountData.tsx — « Mes données » dans le client React (issue #86), mêmes textes, classes et règles que
// Manage/PersonalData : export JSON, et suppression du compte confirmée par le mot de passe et la case à cocher.
// Après la suppression, le serveur a fermé la session de l'app : le client oublie son jeton et revient à l'accueil.
import { useState, type FormEvent } from 'react'
import { deleteAccount, downloadPersonalData } from '../api/accountSettings'
import { ApiError } from '../api/apiFetch'
import { userManager } from '../auth/auth'
import { useI18n } from '../i18n/context'
import { appRoutes } from '../router'
import AccountNav from './AccountNav'
import { useProfileStyles } from './common'
import PasswordField from './PasswordField'

export default function AccountData() {
  useProfileStyles()
  const { t } = useI18n()
  const [downloading, setDownloading] = useState(false)
  const [downloadFailed, setDownloadFailed] = useState(false)
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState(false)
  const [deleting, setDeleting] = useState(false)
  // Message général : refus du serveur (compte administratif, auteur d'articles) ou champs à corriger
  const [deleteError, setDeleteError] = useState<string | null>(null)
  const [errors, setErrors] = useState<Record<string, string[]>>({})

  const download = async () => {
    setDownloading(true)
    setDownloadFailed(false)
    try {
      const file = await downloadPersonalData()
      const url = URL.createObjectURL(file)
      const link = document.createElement('a')
      link.href = url
      link.download = 'sleeptrack-mes-donnees.json'
      link.click()
      URL.revokeObjectURL(url)
    } catch {
      setDownloadFailed(true)
    } finally {
      setDownloading(false)
    }
  }

  const remove = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setDeleting(true)
    setDeleteError(null)
    setErrors({})
    try {
      await deleteAccount(password, confirm)
      await userManager.removeUser()
      window.location.assign(appRoutes.home)
    } catch (error) {
      if (error instanceof ApiError) {
        setErrors(error.fieldErrors)
        setDeleteError(error.status === 409 && error.message ? error.message : t('Your account was not deleted. Check the fields marked below.'))
      } else {
        setDeleteError(t('Your account was not deleted. Check the fields marked below.'))
      }
      setPassword('')
      setConfirm(false)
      setDeleting(false)
    }
  }

  return (
    <div className="container-xxl st-account">
      <header className="st-account__head">
        <h1 className="st-account__title">{t('My account')}</h1>
        <p className="st-account__sub">{t('Your profile, your password and your personal data.')}</p>
      </header>
      <div className="row g-4">
        <AccountNav current="data" />
        <div className="col-12 col-lg-9 col-xl-7 st-auth st-account__panel">
          <section className="st-account__card" aria-labelledby="st-export-title">
            <h2 className="st-account__card-title" id="st-export-title">{t('Download my data')}</h2>
            <p className="st-auth__text">{t('Your sleep data is sensitive: you can get a copy of everything SleepTrack keeps about you, in JSON.')}</p>
            <ul className="st-account__list">
              <li>{t('your account, profile and preferences;')}</li>
              <li>{t('your nights, habits and Sleep Scores;')}</li>
              <li>{t('your reports, credit transactions and purchases;')}</li>
              <li>{t('your support requests and their messages;')}</li>
              <li>{t('your comments and likes.')}</li>
            </ul>
            {downloadFailed && <p className="st-status st-status--error" role="alert">{t('Your data could not be downloaded. Check your connection, then try again.')}</p>}
            <div className="st-account__actions">
              <button type="button" className="btn btn-st" disabled={downloading} onClick={() => { void download() }}>
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2"
                     strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d="M12 3v12M7 10l5 5 5-5M5 21h14" />
                </svg>
                {t('Download my data (JSON)')}
              </button>
            </div>
          </section>

          <section className="st-account__card st-account__card--danger" aria-labelledby="st-delete-title">
            <h2 className="st-account__card-title" id="st-delete-title">{t('Delete my account')}</h2>
            <p className="st-auth__text">{t('Your account and all your personal data (nights, habits, scores, reports, comments) are deleted for good. Purchases and credit transactions are kept for accounting, without any link to you. This cannot be undone.')}</p>
            {deleteError && <p className="st-status st-status--error" role="alert">{deleteError}</p>}
            <form onSubmit={(event) => { void remove(event) }} noValidate>
              <PasswordField id="st-delete-password" label={t('Current password')} autoComplete="current-password"
                             value={password} onChange={setPassword} error={errors.password?.[0]} />
              <div className="st-field">
                <div className="form-check st-check">
                  <input className="form-check-input" type="checkbox" id="st-delete-confirm" required checked={confirm}
                         onChange={(e) => setConfirm(e.target.checked)}
                         aria-invalid={errors.confirm ? 'true' : undefined}
                         aria-describedby={errors.confirm ? 'st-delete-confirm-error' : undefined} />
                  <label className="form-check-label" htmlFor="st-delete-confirm">{t('I understand that my account and my data will be deleted for good.')}</label>
                </div>
                {errors.confirm && <p className="st-error" id="st-delete-confirm-error">{errors.confirm[0]}</p>}
              </div>
              <div className="st-account__actions">
                <button type="submit" className="btn btn-st" disabled={deleting}>{t('Delete my account')}</button>
              </div>
            </form>
          </section>
        </div>
      </div>
    </div>
  )
}
