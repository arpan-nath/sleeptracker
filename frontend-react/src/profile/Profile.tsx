import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import { getProfile, saveProfile, type ProfilePageData, type UpdateProfile } from '../api/profile'
import { backendRoutes } from '../dashboard/routes'
import { useI18n } from '../i18n/context'
import type { Language } from '../i18n/messages'
import { appRoutes } from '../router'
import { useProfileStyles } from './common'

interface ProfileForm {
  dateOfBirth: string
  timezone: string
  targetSleepHours: string
  goal: string
  preferredLanguage: Language
}

export default function Profile() {
  useProfileStyles()
  const { t, setLang } = useI18n()
  const [page, setPage] = useState<ProfilePageData | null>(null)
  const [form, setForm] = useState<ProfileForm | null>(null)
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState(false)
  const [saving, setSaving] = useState(false)
  const [saved, setSaved] = useState(false)
  const [saveError, setSaveError] = useState(false)
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({})

  const load = useCallback(async () => {
    setLoading(true)
    setLoadError(false)
    try {
      const result = await getProfile()
      setPage(result)
      setForm({
        dateOfBirth: result.profile.dateOfBirth ?? '',
        timezone: result.profile.timezone ?? result.defaultTimeZone,
        targetSleepHours: String(result.profile.targetSleepHours ?? result.defaultSleepHours),
        goal: result.profile.goal ?? '',
        preferredLanguage: result.profile.preferredLanguage,
      })
    } catch {
      setLoadError(true)
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    let active = true
    getProfile().then((result) => {
      if (!active) return
      setPage(result)
      setForm({
        dateOfBirth: result.profile.dateOfBirth ?? '',
        timezone: result.profile.timezone ?? result.defaultTimeZone,
        targetSleepHours: String(result.profile.targetSleepHours ?? result.defaultSleepHours),
        goal: result.profile.goal ?? '',
        preferredLanguage: result.profile.preferredLanguage,
      })
    }).catch(() => {
      if (active) setLoadError(true)
    }).finally(() => {
      if (active) setLoading(false)
    })
    return () => { active = false }
  }, [])

  const update = <K extends keyof ProfileForm>(key: K, value: ProfileForm[K]) => {
    setForm((current) => current ? { ...current, [key]: value } : current)
    setSaved(false)
    setSaveError(false)
    setFieldErrors((current) => ({ ...current, [key]: [] }))
  }

  const save = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (!form) return
    setSaving(true)
    setSaved(false)
    setSaveError(false)
    setFieldErrors({})
    const input: UpdateProfile = {
      dateOfBirth: form.dateOfBirth || null,
      timezone: form.timezone,
      targetSleepHours: form.targetSleepHours ? Number(form.targetSleepHours) : null,
      goal: form.goal,
      preferredLanguage: form.preferredLanguage,
    }
    try {
      await saveProfile(input)
      setLang(form.preferredLanguage)
      setSaved(true)
    } catch (error) {
      setSaveError(true)
      if (error instanceof ApiError) setFieldErrors(error.fieldErrors)
    } finally {
      setSaving(false)
    }
  }

  const errorFor = (field: string) => fieldErrors[field]?.[0]
  const invalid = (field: string) => errorFor(field) ? 'true' : undefined
  const describedBy = (field: string, errorId: string, helpId?: string) =>
    [helpId, errorFor(field) ? errorId : null].filter(Boolean).join(' ') || undefined

  return (
    <div className="container-xxl st-account">
      <header className="st-account__head">
        <h1 className="st-account__title">{t('My account')}</h1>
        <p className="st-account__sub">{t('Your profile, your password and your personal data.')}</p>
      </header>

      <div className="row g-4">
        <aside className="col-12 col-lg-3 st-account__aside">
          <nav className="st-account__nav" aria-label={t('Account navigation')}>
            <a className="st-account__link" href={appRoutes.profile} aria-current="page">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><circle cx="12" cy="8" r="4"/><path d="M5 20a7 7 0 0 1 14 0"/></svg>
              <span>{t('Profile')}</span>
            </a>
            <a className="st-account__link" href={backendRoutes.accountPassword}>
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><rect x="4" y="11" width="16" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/></svg>
              <span>{t('Password')}</span>
            </a>
            <a className="st-account__link" href={backendRoutes.accountTwoFactor}>
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M12 3 4 7v5c0 5 3.5 8.5 8 9 4.5-.5 8-4 8-9V7z"/><path d="m9 12 2 2 4-4"/></svg>
              <span>{t('Two-factor authentication')}</span>
            </a>
            <a className="st-account__link" href={backendRoutes.accountData}>
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><ellipse cx="12" cy="5" rx="8" ry="3"/><path d="M4 5v6c0 1.66 3.58 3 8 3s8-1.34 8-3V5M4 11v6c0 1.66 3.58 3 8 3s8-1.34 8-3v-6"/></svg>
              <span>{t('My data')}</span>
            </a>
          </nav>
        </aside>

        <div className="col-12 col-lg-9 col-xl-7 st-auth st-account__panel">
          <section className="st-account__card" aria-labelledby="st-profile-title">
            <h2 className="st-account__card-title" id="st-profile-title">{t('Profile')}</h2>
            <p className="st-auth__text">{t('Your sleep goal is used to score the duration of your nights; your time zone sets the date of each day.')}</p>

            {page?.needsPersonalProfile && <p className="st-status" role="status">{t('Complete your personal profile before using sleep tracking. Your administrative access remains available.')}</p>}
            {saved && <p className="st-status" role="status">{t('Your profile has been saved.')}</p>}
            {saveError && <p className="st-status st-status--error" role="alert">{t('Your profile was not saved. Check the fields marked below.')}</p>}
            {loading && <p className="st-help" role="status">{t('Loading your profile…')}</p>}
            {loadError && <div className="st-status st-status--error" role="alert"><p>{t('Your profile could not be loaded. Check your connection, then try again.')}</p><button className="btn btn-st-ghost" type="button" onClick={() => { void load() }}>{t('Try again')}</button></div>}

            {page && form && (
              <form onSubmit={(event) => { void save(event) }} noValidate>
                <div className="st-field">
                  <p className="form-label mb-1">{t('Email address')}</p>
                  <p className="st-account__readonly">{page.profile.email}</p>
                </div>

                <div className="st-auth__grid">
                  <div className="st-field">
                    <label className="form-label" htmlFor="st-profile-birth">{t('Date of birth')}</label>
                    <input className="form-control" id="st-profile-birth" type="date" required value={form.dateOfBirth}
                      aria-invalid={invalid('dateOfBirth')} aria-describedby={describedBy('dateOfBirth', 'st-profile-birth-error')}
                      onChange={(event) => update('dateOfBirth', event.target.value)} />
                    {errorFor('dateOfBirth') && <p className="st-error" id="st-profile-birth-error">{errorFor('dateOfBirth')}</p>}
                  </div>
                  <div className="st-field">
                    <label className="form-label" htmlFor="st-profile-hours">{t('Sleep goal per night')}</label>
                    <select className="form-select" id="st-profile-hours" required value={form.targetSleepHours}
                      aria-invalid={invalid('targetSleepHours')} aria-describedby={describedBy('targetSleepHours', 'st-profile-hours-error', 'st-profile-hours-help')}
                      onChange={(event) => update('targetSleepHours', event.target.value)}>
                      {page.sleepHours.map((hours) => <option key={hours} value={String(hours)}>{t('{0} hours', hours)}</option>)}
                    </select>
                    <p className="st-help" id="st-profile-hours-help">{t('Changing it recalculates your Sleep Scores.')}</p>
                    {errorFor('targetSleepHours') && <p className="st-error" id="st-profile-hours-error">{errorFor('targetSleepHours')}</p>}
                  </div>
                </div>

                <div className="st-auth__grid">
                  <div className="st-field">
                    <label className="form-label" htmlFor="st-profile-timezone">{t('Time zone')}</label>
                    <select className="form-select" id="st-profile-timezone" required value={form.timezone}
                      aria-invalid={invalid('timezone')} aria-describedby={describedBy('timezone', 'st-profile-timezone-error')}
                      onChange={(event) => update('timezone', event.target.value)}>
                      {page.timeZones.map((zone) => <option key={zone.id} value={zone.id}>{zone.label}</option>)}
                    </select>
                    {errorFor('timezone') && <p className="st-error" id="st-profile-timezone-error">{errorFor('timezone')}</p>}
                  </div>
                  <div className="st-field">
                    <label className="form-label" htmlFor="st-profile-language">{t('Preferred language')}</label>
                    <select className="form-select" id="st-profile-language" required value={form.preferredLanguage}
                      aria-invalid={invalid('preferredLanguage')} aria-describedby={describedBy('preferredLanguage', 'st-profile-language-error')}
                      onChange={(event) => update('preferredLanguage', event.target.value as Language)}>
                      <option value="fr" lang="fr">Français</option>
                      <option value="en" lang="en">English</option>
                      <option value="es" lang="es">Español</option>
                    </select>
                    {errorFor('preferredLanguage') && <p className="st-error" id="st-profile-language-error">{errorFor('preferredLanguage')}</p>}
                  </div>
                </div>

                <div className="st-field">
                  <label className="form-label" htmlFor="st-profile-goal">{t('Personal goal')}</label>
                  <textarea className="form-control" id="st-profile-goal" rows={3} maxLength={page.maxGoalLength} required value={form.goal}
                    aria-invalid={invalid('goal')} aria-describedby={describedBy('goal', 'st-profile-goal-error')}
                    onChange={(event) => update('goal', event.target.value)} />
                  {errorFor('goal') && <p className="st-error" id="st-profile-goal-error">{errorFor('goal')}</p>}
                </div>

                <div className="st-account__actions">
                  <button type="submit" className="btn btn-st" disabled={saving}>{saving ? t('Saving…') : t('Save my profile')}</button>
                </div>
              </form>
            )}
          </section>
        </div>
      </div>
    </div>
  )
}
