// src/shell/AppFooter.tsx — pied de page du client React (issue #86), même structure et mêmes classes que
// _Footer.cshtml (espace membre) : logo et slogan, « Naviguer », « À propos » (seule la confidentialité existe dans
// l'app Razor), copyright. Sans les icônes de réseaux sociaux du MVC : elles ne mènent nulle part (« # »).
import { useI18n } from '../i18n/context'
import { appRoutes, followLink } from '../router'
import { adminNavItems, navItems, publicNavItems } from './navigation'

export default function AppFooter({ publicMode = false, adminSpace = false }: { publicMode?: boolean; adminSpace?: boolean }) {
  const { t } = useI18n()
  const links = adminSpace ? adminNavItems : publicMode ? publicNavItems : navItems
  // Administration : logo vers son accueil, slogan « Administration » et seulement le lien « Admin », comme _Footer.cshtml
  const home = adminSpace ? appRoutes.admin : appRoutes.home
  return (
    <footer className="st-footer">
      <div className="container-xxl">
        <div className="row gy-5">
          <div className="col-12 col-lg-6">
            <a className="st-brand" href={home} onClick={(event) => followLink(event, home)}>
              <span className="st-brand__icon" aria-hidden="true">
                <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor"
                     strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round">
                  <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
                </svg>
              </span>
              <span className="st-brand__name">SleepTrack</span>
            </a>
            <p className="st-footer__tagline">
              {adminSpace ? t('Administration') : t('Track your sleep habits and improve your quality of life. Join our community of savvy sleepers.')}
            </p>
          </div>

          <nav className="col-6 col-lg-3" aria-labelledby="st-footer-nav">
            <h2 className="st-footer__title" id="st-footer-nav">{t('Navigate')}</h2>
            <ul className="list-unstyled st-footer__links">
              {links.map((item) => (
                <li key={item.key}>
                  <a href={item.href} onClick={item.screens ? (e) => followLink(e, item.href) : undefined}>
                    {t(item.footerLabel)}
                  </a>
                </li>
              ))}
            </ul>
          </nav>

          <nav className="col-6 col-lg-3" aria-labelledby="st-footer-about">
            <h2 className="st-footer__title" id="st-footer-about">{t('About')}</h2>
            <ul className="list-unstyled st-footer__links">
              <li><a href={appRoutes.privacy} onClick={(event) => followLink(event, appRoutes.privacy)}>{t('Privacy')}</a></li>
            </ul>
          </nav>
        </div>

        <div className="st-footer__bottom d-flex flex-column flex-md-row justify-content-between gap-2">
          <p className="mb-0">&copy; {new Date().getFullYear()} SleepTrack. {t('All rights reserved.')}</p>
          <p className="mb-0">{t('Made with care for sleepers around the world')}</p>
        </div>
      </div>
    </footer>
  )
}
