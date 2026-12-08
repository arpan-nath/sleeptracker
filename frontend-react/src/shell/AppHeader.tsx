// src/shell/AppHeader.tsx — en-tête du client React (issue #86), même structure et mêmes classes que _Header.cshtml :
// logo, liens de navigation, langue, thème, menu du compte.
// En-tête en verre dans les espaces React, sauf l'accueil qui garde une version opaque au-dessus de ses photos.
// La navigation défile sous le logo aux largeurs réduites (glass/glass.css), y compris dans l'espace admin.
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { useI18n } from '../i18n/context'
import { languages, type Language } from '../i18n/messages'
import { appRoutes, followLink, type Screen } from '../router'
import { currentTheme, setTheme, type Theme } from '../theme'
import { adminNavItems, navItems, publicNavItems } from './navigation'
import UserMenu from './UserMenu'
import { useScrollableNav } from './useScrollableNav'

export default function AppHeader({ screen, publicMode = false, adminSpace = false }: { screen: Screen; publicMode?: boolean; adminSpace?: boolean }) {
  const { t, lang } = useI18n()
  const links = adminSpace ? adminNavItems
    : publicMode ? publicNavItems.filter(item => item.key === 'articles' || item.key === 'equipment') : navItems
  // Logo : accueil de l'espace courant, comme _Header.cshtml
  const home = adminSpace ? appRoutes.admin : appRoutes.home
  const [theme, setThemeState] = useState<Theme>(currentTheme)
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false)
  const headerRef = useRef<HTMLElement>(null)
  const mobileMenuButtonRef = useRef<HTMLButtonElement>(null)
  const toggleTheme = () => {
    const next = theme === 'dark' ? 'light' : 'dark'
    setTheme(next)
    setThemeState(next)
  }

  // Pastille du lien actif : elle glisse entre les liens et se recalcule si l'écran, la langue ou leur largeur change.
  const navRef = useRef<HTMLUListElement>(null)
  useLayoutEffect(() => {
    const nav = navRef.current
    if (!nav) return
    let frame = 0
    const place = () => {
      const active = nav.querySelector<HTMLElement>('.nav-link.active')
      if (!active) { nav.removeAttribute('data-st-pill'); return }
      // Mesures fractionnaires : sur téléphone, les liens s'étirent et offsetWidth arrondirait la pastille
      const link = active.getBoundingClientRect()
      const box = nav.getBoundingClientRect()
      nav.style.setProperty('--st-pill-x', `${link.left - box.left - nav.clientLeft + nav.scrollLeft}px`)
      nav.style.setProperty('--st-pill-w', `${link.width}px`)
      // Première position sans glissement ; ensuite seulement, la pastille glisse
      if (!nav.hasAttribute('data-st-pill')) {
        nav.setAttribute('data-st-pill', '')
        frame = requestAnimationFrame(() => nav.setAttribute('data-st-pill', 'ready'))
      }
      // Pilule qui défile (téléphone, tablette) : le lien actif reste visible
      if (nav.scrollWidth > nav.clientWidth) nav.scrollLeft = active.offsetLeft - (nav.clientWidth - active.offsetWidth) / 2
    }
    place()
    // La pilule garde sa taille quand un lien change de largeur (police chargée, langue) : on observe aussi les liens
    const observer = new ResizeObserver(place)
    observer.observe(nav)
    nav.querySelectorAll('.nav-link').forEach((link) => observer.observe(link))
    void document.fonts?.ready.then(place)
    return () => {
      observer.disconnect()
      cancelAnimationFrame(frame)
    }
  }, [screen, lang, links.length])
  // Pilule trop large pour l'écran : défilement à la molette et en la tirant, fondu du côté des liens cachés
  useScrollableNav(navRef, [screen, lang, links.length])

  useEffect(() => { setMobileMenuOpen(false) }, [screen, publicMode])
  useEffect(() => {
    if (!mobileMenuOpen) return
    const closeOnOutsideClick = (event: PointerEvent) => {
      if (!headerRef.current?.contains(event.target as Node)) setMobileMenuOpen(false)
    }
    const closeOnEscape = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return
      setMobileMenuOpen(false)
      mobileMenuButtonRef.current?.focus()
    }
    const closeOnWideResize = () => {
      if (window.innerWidth >= 576) setMobileMenuOpen(false)
    }
    document.addEventListener('pointerdown', closeOnOutsideClick)
    document.addEventListener('keydown', closeOnEscape)
    window.addEventListener('resize', closeOnWideResize)
    return () => {
      document.removeEventListener('pointerdown', closeOnOutsideClick)
      document.removeEventListener('keydown', closeOnEscape)
      window.removeEventListener('resize', closeOnWideResize)
    }
  }, [mobileMenuOpen])

  return (
    <header ref={headerRef} className={`st-header sticky-top ${screen === 'home' ? 'st-header--home' : 'st-header--glass'}`}>
      <nav className="navbar navbar-expand" aria-label={t('Main navigation')}>
        <div className="container-xxl st-app-header">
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
            <div className="d-flex align-items-center gap-1 gap-sm-2">
              <Preferences selectId="st-lang-select" theme={theme} onToggleTheme={toggleTheme} />
            </div>
            {publicMode ? (
              <>
                <a className="btn btn-st-ghost st-header__login d-none d-sm-inline-flex"
                   href={'/Identity/Account/Login?ReturnUrl=' + encodeURIComponent(window.location.pathname + window.location.search)}>
                  {t('Log in')}
                </a>
                <a className="btn btn-st d-none d-sm-inline-flex" href={'/Identity/Account/Register?returnUrl=' + encodeURIComponent(window.location.pathname + window.location.search)}>{t('Sign up')}</a>
                <div className="st-header__mobile-actions d-sm-none">
                  <button ref={mobileMenuButtonRef} type="button" className="btn st-icon-btn st-header__burger d-inline-flex"
                          aria-label={t(mobileMenuOpen ? 'Close menu' : 'Open menu')}
                          aria-controls="st-header-mobile-auth" aria-expanded={mobileMenuOpen}
                          onClick={() => setMobileMenuOpen(open => !open)}>
                    <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor"
                         strokeWidth="2" strokeLinecap="round" aria-hidden="true">
                      {mobileMenuOpen ? <path d="M6 6l12 12M18 6L6 18" /> : <path d="M4 6h16M4 12h16M4 18h16" />}
                    </svg>
                  </button>
                  <div id="st-header-mobile-auth" className="st-header__mobile-auth" hidden={!mobileMenuOpen}>
                    <a className="btn btn-st-ghost"
                       href={'/Identity/Account/Login?ReturnUrl=' + encodeURIComponent(window.location.pathname + window.location.search)}>
                      {t('Log in')}
                    </a>
                    <a className="btn btn-st"
                       href={'/Identity/Account/Register?returnUrl=' + encodeURIComponent(window.location.pathname + window.location.search)}>
                      {t('Sign up')}
                    </a>
                  </div>
                </div>
              </>
            ) : <UserMenu adminSpace={adminSpace} />}
          </div>

          <div className="navbar-collapse st-app-header__links">
            <ul className="navbar-nav mx-auto st-app-header__nav" ref={navRef}>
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
          </div>
        </div>
      </nav>
    </header>
  )
}

/** Langue et thème : visibles dans l'en-tête en verre à toutes les largeurs. */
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
