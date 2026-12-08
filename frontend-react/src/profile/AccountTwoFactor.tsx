// src/profile/AccountTwoFactor.tsx — « Double authentification » du compte dans le client React (issue #101), mêmes
// textes, classes et parcours que Manage/TwoFactorAuthentication, EnableAuthenticator et ShowRecoveryCodes : état,
// activation (QR code, clé, premier code), codes de récupération affichés une seule fois, oubli du navigateur,
// désactivation et nouvelle clé.
import { useEffect, useRef, useState, type FormEvent, type RefObject } from 'react'
import { ApiError } from '../api/apiFetch'
import {
  disableTwoFactor, enableTwoFactor, forgetBrowser, getAuthenticatorSetup, getTwoFactor, newRecoveryCodes, resetAuthenticator,
  type AuthenticatorSetup, type TwoFactorState,
} from '../api/twoFactor'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import AccountNav from './AccountNav'
import { useProfileStyles } from './common'

type View = { kind: 'overview' } | { kind: 'setup' } | { kind: 'codes'; codes: string[] }

export default function AccountTwoFactor() {
  useProfileStyles()
  const { t } = useI18n()
  const [view, setView] = useState<View>({ kind: 'overview' })
  const [state, setState] = useState<TwoFactorState | null>(null)
  const [loadFailed, setLoadFailed] = useState(false)
  const [notice, setNotice] = useState<MessageKey | null>(null)
  const [busy, setBusy] = useState(false)
  const [failed, setFailed] = useState(false)
  const title = useRef<HTMLHeadingElement>(null)

  const reload = () => getTwoFactor()
    .then((next) => { setState(next); setLoadFailed(false) })
    .catch(() => setLoadFailed(true))
  useEffect(() => { void reload() }, [])

  // Changement d'étape (pas à l'ouverture de l'écran) : le focus va au titre de la carte, comme après le chargement
  // d'une page Razor
  const shownView = useRef(view)
  useEffect(() => {
    if (shownView.current === view) return
    shownView.current = view
    title.current?.focus()
  }, [view])

  const show = (next: View, message: MessageKey | null = null) => {
    setNotice(message)
    setFailed(false)
    setView(next)
  }

  // Action qui recharge l'état puis revient à l'aperçu (avec un message), ou mène à l'étape suivante
  const act = async (action: () => Promise<View | MessageKey | null>) => {
    setBusy(true)
    setFailed(false)
    try {
      const result = await action()
      await reload()
      if (result && typeof result === 'object') show(result)
      else show({ kind: 'overview' }, result)
    } catch {
      setFailed(true)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="container-xxl st-account">
      <header className="st-account__head">
        <h1 className="st-account__title">{t('My account')}</h1>
        <p className="st-account__sub">{t('Your profile, your password and your personal data.')}</p>
      </header>
      <div className="row g-4">
        <AccountNav current="twoFactor" />
        <div className="col-12 col-lg-9 col-xl-7 st-auth st-account__panel">
          {view.kind === 'setup' ? (
            <Setup titleRef={title} onCancel={() => show({ kind: 'overview' })}
                   onEnabled={(codes) => { void reload(); show(codes ? { kind: 'codes', codes } : { kind: 'overview' }, codes ? null : 'Two-factor authentication is on.') }} />
          ) : view.kind === 'codes' ? (
            <section className="st-account__card" aria-labelledby="st-codes-title">
              <h2 className="st-account__card-title" id="st-codes-title" tabIndex={-1} ref={title}>{t('Recovery codes')}</h2>
              <p className="st-status" role="status">{t('Keep these codes in a safe place. Each one lets you log in once if you lose your phone. They will not be shown again.')}</p>
              <ul className="st-codes" aria-label={t('Recovery codes')}>
                {view.codes.map((code) => <li key={code}><code>{code}</code></li>)}
              </ul>
              <div className="st-account__actions">
                <button type="button" className="btn btn-st" onClick={() => show({ kind: 'overview' }, state?.enabled ? 'Two-factor authentication is on.' : null)}>
                  {t('I have saved my codes')}
                </button>
              </div>
            </section>
          ) : (
            <>
              <section className="st-account__card" aria-labelledby="st-2fa-title">
                <h2 className="st-account__card-title" id="st-2fa-title" tabIndex={-1} ref={title}>{t('Two-factor authentication')}</h2>
                <p className="st-auth__text">{t('At login, after your password, SleepTrack asks for a 6-digit code from an authenticator app on your phone (Google Authenticator, Microsoft Authenticator, 2FAS…).')}</p>
                {notice && <p className="st-status" role="status">{t(notice)}</p>}
                {failed && <p className="st-status st-status--error" role="alert">{t('The server could not be reached. Check your connection, then try again.')}</p>}
                {state === null && !loadFailed && <p className="st-help" role="status">{t('Loading…')}</p>}
                {loadFailed && (
                  <div role="alert">
                    <p className="st-status st-status--error">{t('The server could not be reached. Check your connection, then try again.')}</p>
                    <button type="button" className="btn btn-st-ghost" onClick={() => { void reload() }}>{t('Try again')}</button>
                  </div>
                )}
                {state && !state.enabled && (
                  <>
                    <p className="st-account__state">{t('Status:')} <strong>{t('off')}</strong></p>
                    <div className="st-account__actions">
                      <button type="button" className="btn btn-st" onClick={() => show({ kind: 'setup' })}>{t('Turn on two-factor authentication')}</button>
                    </div>
                  </>
                )}
                {state?.enabled && (
                  <>
                    <p className="st-account__state">{t('Status:')} <strong>{t('on')}</strong></p>
                    {state.recoveryCodesLeft <= 3 ? (
                      <p className="st-status st-status--error" role="status">
                        {state.recoveryCodesLeft === 0
                          ? t('You have no recovery codes left. Generate new ones.')
                          : t('You have {0} recovery codes left. Generate new ones soon.', state.recoveryCodesLeft)}
                      </p>
                    ) : (
                      <p className="st-auth__text">{t('Recovery codes left: {0}.', state.recoveryCodesLeft)}</p>
                    )}
                    <div className="st-account__actions">
                      <button type="button" className="btn btn-st-ghost" disabled={busy}
                              onClick={() => { void act(async () => ({ kind: 'codes', codes: (await newRecoveryCodes()).recoveryCodes ?? [] })) }}>
                        {t('Generate new recovery codes')}
                      </button>
                      <button type="button" className="btn btn-st-ghost" onClick={() => show({ kind: 'setup' })}>{t('Set up another app')}</button>
                      {state.machineRemembered && (
                        <button type="button" className="btn btn-st-ghost" disabled={busy}
                                onClick={() => { void act(async () => { await forgetBrowser(); return 'This browser will ask for a code again at the next login.' }) }}>
                          {t('Forget this browser')}
                        </button>
                      )}
                    </div>
                  </>
                )}
              </section>

              {state?.enabled && (
                <section className="st-account__card st-account__card--danger" aria-labelledby="st-2fa-off-title">
                  <h2 className="st-account__card-title" id="st-2fa-off-title">{t('Turn off or reset')}</h2>
                  <p className="st-auth__text">{t('Turning it off makes your account less safe. Resetting creates a new key: your current app stops working until you set it up again.')}</p>
                  <div className="st-account__actions">
                    <button type="button" className="btn btn-st" disabled={busy}
                            onClick={() => { void act(async () => { await disableTwoFactor(); return 'Two-factor authentication is off.' }) }}>
                      {t('Turn off two-factor authentication')}
                    </button>
                    <button type="button" className="btn btn-st-ghost" disabled={busy}
                            onClick={() => { void act(async () => { await resetAuthenticator(); return { kind: 'setup' } }) }}>
                      {t('Reset the key')}
                    </button>
                  </div>
                </section>
              )}
            </>
          )}
        </div>
      </div>
    </div>
  )
}

/** Activation : QR code et clé de l'application, puis un premier code à 6 chiffres (EnableAuthenticator). */
function Setup({ titleRef, onCancel, onEnabled }: {
  titleRef: RefObject<HTMLHeadingElement | null>
  onCancel: () => void
  onEnabled: (codes: string[] | null) => void
}) {
  const { t } = useI18n()
  const [setup, setSetup] = useState<AuthenticatorSetup | null>(null)
  const [loadFailed, setLoadFailed] = useState(false)
  const [code, setCode] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [failed, setFailed] = useState(false)
  const [busy, setBusy] = useState(false)
  const input = useRef<HTMLInputElement>(null)

  useEffect(() => {
    let active = true
    getAuthenticatorSetup()
      .then((result) => { if (active) setSetup(result) })
      .catch(() => { if (active) setLoadFailed(true) })
    return () => { active = false }
  }, [])

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    setBusy(true)
    setFailed(false)
    try {
      const result = await enableTwoFactor(code)
      onEnabled(result.recoveryCodes)
    } catch (err) {
      // Comme la page Razor : le code saisi n'est pas réaffiché après une erreur
      setCode('')
      if (err instanceof ApiError && err.fieldErrors.code?.length) {
        setError(err.fieldErrors.code[0])
        input.current?.focus()
      } else {
        setFailed(true)
      }
    } finally {
      setBusy(false)
    }
  }

  return (
    <section className="st-account__card" aria-labelledby="st-enable-title">
      <h2 className="st-account__card-title" id="st-enable-title" tabIndex={-1} ref={titleRef}>{t('Turn on two-factor authentication')}</h2>
      {error && <p className="st-status st-status--error" role="alert">{t('Two-factor authentication was not turned on. Check the code below.')}</p>}
      {failed && <p className="st-status st-status--error" role="alert">{t('The server could not be reached. Check your connection, then try again.')}</p>}
      {loadFailed && <p className="st-status st-status--error" role="alert">{t('The server could not be reached. Check your connection, then try again.')}</p>}
      <ol className="st-steps">
        <li>
          <p className="st-steps__title">{t('Install an authenticator app on your phone.')}</p>
          <p className="st-help mt-0">{t('For example Google Authenticator, Microsoft Authenticator or 2FAS.')}</p>
        </li>
        <li>
          <p className="st-steps__title">{t('Scan this QR code with the app.')}</p>
          {setup ? (
            <>
              {/* SVG produit par le serveur (AuthenticatorSetup), affiché comme image : aucun script ne peut s'y exécuter */}
              <div className="st-qr">
                <img src={`data:image/svg+xml;charset=utf-8,${encodeURIComponent(setup.qrSvg)}`}
                     alt={t('QR code to add SleepTrack to your authenticator app')} />
              </div>
              <p className="st-help">{t('No camera? Enter this key in the app:')}</p>
              <p className="st-key"><code>{setup.sharedKey}</code></p>
            </>
          ) : !loadFailed && <p className="st-help" role="status">{t('Loading…')}</p>}
        </li>
        <li>
          <form noValidate onSubmit={(e) => { void submit(e) }}>
            <div className="st-field">
              <label className="form-label st-steps__title" htmlFor="st-2fa-code">{t('Enter the 6-digit code shown in the app.')}</label>
              <input ref={input} className="form-control st-code" id="st-2fa-code" type="text" inputMode="numeric" autoComplete="one-time-code"
                     maxLength={7} required value={code} onChange={(e) => { setCode(e.target.value); setError(null) }}
                     aria-invalid={error ? true : undefined} aria-describedby={error ? 'st-2fa-code-error' : undefined} />
              {error && <p className="st-error" id="st-2fa-code-error">{error}</p>}
            </div>
            <div className="st-account__actions">
              <button type="submit" className="btn btn-st" disabled={busy || !setup}>{t('Check the code and turn it on')}</button>
              <button type="button" className="btn btn-st-ghost" onClick={onCancel}>{t('Cancel')}</button>
            </div>
          </form>
        </li>
      </ol>
    </section>
  )
}
