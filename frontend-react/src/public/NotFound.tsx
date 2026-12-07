// src/public/NotFound.tsx — adresse inconnue sous /app/ (issue #86), comme Views/Home/StatusCode.cshtml (404) : même
// texte, mêmes classes (auth.css) et mêmes actions selon le visiteur : connexion, tableau de bord ou administration.
import authCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/auth.css?inline'
import { useI18n } from '../i18n/context'
import { appRoutes, followLink } from '../router'
import { useAccountAccess } from '../shell/accountAccess'
import { usePageStyles } from '../usePageStyles'

export default function NotFound({ publicMode = false }: { publicMode?: boolean }) {
  usePageStyles(authCss)
  const { t } = useI18n()
  return (
    <div className="container-xxl st-auth">
      <header className="st-auth__head">
        <span className="st-brand__icon st-auth__logo" aria-hidden="true">
          <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round">
            <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
          </svg>
        </span>
        <p className="st-auth__code">{t('Error {0}', 404)}</p>
        <h1 className="st-auth__title">{t('Page not found')}</h1>
        <p className="st-auth__sub">{t('This address leads nowhere. The page may have moved, or the link is incomplete.')}</p>
      </header>
      <section className="st-auth__card">
        <div className="st-auth__actions">
          {publicMode ? <PublicActions /> : <MemberActions />}
        </div>
      </section>
    </div>
  )
}

function ArticlesLink() {
  const { t } = useI18n()
  return <a className="btn btn-st-ghost" href={appRoutes.articles} onClick={(e) => followLink(e, appRoutes.articles)}>{t('Read the articles')}</a>
}

function PublicActions() {
  const { t } = useI18n()
  return (
    <>
      <a className="btn btn-st" href={`/Identity/Account/Login?ReturnUrl=${encodeURIComponent(appRoutes.dashboard)}`}>{t('Log in')}</a>
      <ArticlesLink />
    </>
  )
}

/** Compte sans espace usager (administrateur pur) : seulement l'administration, comme Razor (#70). */
function MemberActions() {
  const { t } = useI18n()
  const access = useAccountAccess()
  if (access && !access.hasUserSpace && access.canAccessAdministration) {
    return <a className="btn btn-st" href={appRoutes.admin} onClick={(e) => followLink(e, appRoutes.admin)}>{t('Administration')}</a>
  }
  return (
    <>
      <a className="btn btn-st" href={appRoutes.dashboard} onClick={(e) => followLink(e, appRoutes.dashboard)}>{t('Go to my dashboard')}</a>
      <ArticlesLink />
    </>
  )
}
