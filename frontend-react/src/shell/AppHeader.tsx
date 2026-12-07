// src/shell/AppHeader.tsx — en-tête du client React (issue #86), même structure et mêmes classes que _Header.cshtml
// (espace membre) : logo, liens de navigation, langue, thème, menu du compte. Sous 1200 px, les liens passent dans un
// menu « burger » (et la langue et le thème aussi sous 576 px), ouvert sans Bootstrap JS (classe .show de Bootstrap).
import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react'
import { useI18n } from '../i18n/context'
import { languages, type Language } from '../i18n/messages'
import { appRoutes, followLink, type Screen } from '../router'
import { currentTheme, setTheme, type Theme } from '../theme'
import { adminNavItems, navItems, publicNavItems } from './navigation'
import UserMenu from './UserMenu'

export default function AppHeader({ screen, publicMode = false, adminSpace = false }: { screen: Screen; publicMode?: boolean; adminSpace?: boolean }) {
  const { t } = useI18n()
  const links = adminSpace ? adminNavItems
    : publicMode ? publicNavItems.filter(item => item.key === 'articles' || item.key === 'equipment') : navItems
  // Logo : accueil de l'espace courant, comme _Header.cshtml
  const home = adminSpace ? appRoutes.admin : appRoutes.home
  const [theme, setThemeState] = useState<Theme>(currentTheme)
  const toggleTheme = () => {
    const next = theme === 'dark' ? 'light' : 'dark'
    setTheme(next)
    setThemeState(next)
  }

  // Menu burger (< 1200 px) : se ferme au changement d'écran, avec Échap et au clic à l'extérieur de l'en-tête
  const [menuOpen, setMenuOpen] = useState(false)
  const header = useRef<HTMLElement>(null)
  const toggler = useRef<HTMLButtonElement>(null)
  const navId = useId()
  // Changement d'écran : le menu se referme (état ajusté pendant le rendu, sans effet en cascade)
  const [menuScreen, setMenuScreen] = useState(screen)
  if (menuScreen !== screen) {
    setMenuScreen(screen)
    setMenuOpen(false)
  }
  useEffect(() => {
    if (!menuOpen) return
    const outside = (event: PointerEvent) => {
      if (!header.current?.contains(event.target as Node)) setMenuOpen(false)
    }
    document.addEventListener('pointerdown', outside)
    return () => document.removeEventListener('pointerdown', outside)
  }, [menuOpen])
  const onKeyDown = (event: KeyboardEvent) => {
    // Le menu du compte gère son propre Échap (il est fermé ici si l'événement lui revient)
    if (event.key !== 'Escape' || !menuOpen || event.defaultPrevented) return
    setMenuOpen(false)
    toggler.current?.focus()
  }

  return (
    <header className="st-header sticky-top" ref={header} onKeyDown={onKeyDown}>
      <nav className="navbar navbar-expand-xl" aria-label={t('Main navigation')}>
        <div className="container-xxl">
          <a className="navbar-brand st-brand" href={home} onClick={(event) => followLink(event, home)}>
            <span className="st-brand__icon" aria-hidden="true">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2"
                   strokeLinecap="round" strokeLinejoin="round">
                <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
              </svg>
            </span>
            <span className="st-brand__name">SleepTrack</span>
          </a>

          {/* Actions : à droite sur ordinateur, à côté du logo sur téléphone */}
          <div className="st-header__actions d-flex align-items-center gap-1 gap-sm-2 ms-auto order-xl-last">
            <div className="d-none d-sm-flex align-items-center gap-2">
              <Preferences selectId="st-lang-select" theme={theme} onToggleTheme={toggleTheme} />
            </div>
            {publicMode ? (
              <>
                <a className="btn btn-st-ghost d-none d-md-inline-flex"
                   href={'/Identity/Account/Login?ReturnUrl=' + encodeURIComponent(window.location.pathname + window.location.search)}>
                  {t('Log in')}
                </a>
                <a className="btn btn-st" href={'/Identity/Account/Register?returnUrl=' + encodeURIComponent(window.location.pathname + window.location.search)}>{t('Sign up')}</a>
              </>
            ) : <UserMenu adminSpace={adminSpace} />}
            <button ref={toggler} className="navbar-toggler st-icon-btn" type="button"
                    aria-controls={navId} aria-expanded={menuOpen} aria-label={t('Menu')}
                    onClick={() => setMenuOpen((open) => !open)}>
              <span className="navbar-toggler-icon" />
            </button>
          </div>

          <div className={`collapse navbar-collapse${menuOpen ? ' show' : ''}`} id={navId}>
            <ul className="navbar-nav mx-auto">
              {links.map((item) => {
                const active = !!item.screens?.includes(screen)
                return (
                  <li className="nav-item" key={item.key}>
                    <a className={`nav-link${active ? ' active' : ''}`} href={item.href}
                       aria-current={active ? 'page' : undefined}
                       onClick={item.screens ? (e) => followLink(e, item.href) : undefined}>
                      {t(item.label)}
                    </a>
                  </li>
                )
              })}
            </ul>
            <div className="st-menu-prefs d-flex d-sm-none align-items-center gap-2">
              <Preferences selectId="st-lang-select-menu" theme={theme} onToggleTheme={toggleTheme} />
            </div>
          </div>
        </div>
      </nav>
    </header>
  )
}

/** Langue et thème : dans la barre (≥ 576 px) et dans le menu burger (< 576 px), comme dans _Header.cshtml. */
function Preferences({ selectId, theme, onToggleTheme }: { selectId: string; theme: Theme; onToggleTheme: () => void }) {
  const { t, lang, setLang } = useI18n()
  return (
    <>
      <div className="st-lang">
        <label className="visually-hidden" htmlFor={selectId}>{t('Language')}</label>
        <select id={selectId} className="form-select form-select-sm" value={lang}
                onChange={(e) => setLang(e.target.value as Language)}>
          {languages.map((l) => <option key={l} value={l} lang={l}>{l.toUpperCase()}</option>)}
        </select>
      </div>
      <button type="button" className="btn st-icon-btn" aria-label={t('Dark mode')}
              aria-pressed={theme === 'dark'} onClick={onToggleTheme}>
        <svg className="st-icon-sun" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor"
             strokeWidth="2" strokeLinecap="round" aria-hidden="true">
          <circle cx="12" cy="12" r="4" />
          <path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41" />
        </svg>
        <svg className="st-icon-moon" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor"
             strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
        </svg>
      </button>
    </>
  )
}
