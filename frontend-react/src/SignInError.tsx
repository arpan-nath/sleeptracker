// src/SignInError.tsx — échec du retour de connexion (code expiré, page rechargée…) : on propose de se reconnecter
// plutôt que de relancer la connexion en boucle.
import { signIn } from './auth/auth'
import { useI18n } from './i18n/context'

export default function SignInError() {
  const { t } = useI18n()
  return (
    <main id="main" className="container-xxl st-dash">
      <h1 className="st-dash__title">{t('My dashboard')}</h1>
      <div className="st-card st-dash__state" role="alert">
        <p>{t('Sign-in failed. Try again in a moment.')}</p>
        <button type="button" className="btn btn-st" onClick={() => void signIn()}>{t('Log in')}</button>
      </div>
    </main>
  )
}
