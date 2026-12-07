// src/shell/AppHeader.tsx — en-tête du client React (issue #86), même structure et mêmes classes que _Header.cshtml :
// logo, liens de navigation, langue, thème, menu du compte.
// Écrans « verre » (ticket 82, comme la vidéo de référence) : plus de barre, trois îlots de verre posés sur la photo —
// logo, liens dans une pilule (l'écran affiché en pastille pleine qui glisse d'un lien à l'autre), actions. La pilule
// reste visible à toutes les largeurs : sous 1200 px elle passe sous le logo et défile (glass/glass.css).
// Administration (sans verre, comme Razor) : barre de _Header.cshtml, liens dans un menu « burger » sous 1200 px (et la
// langue et le thème aussi sous 576 px), ouvert sans Bootstrap JS (classe .show de Bootstrap).
import { useEffect, useId, useLayoutEffect, useRef, useState, type KeyboardEvent } from 'react'
import { useI18n } from '../i18n/context'
import { languages, type Language } from '../i18n/messages'
import { appRoutes, followLink, type Screen } from '../router'
import { currentTheme, setTheme, type Theme } from '../theme'
import { adminNavItems, navItems, publicNavItems } from './navigation'
import UserMenu from './UserMenu'

export default function AppHeader({ screen, publicMode = false, adminSpace = false }: { screen: Screen; publicMode?: boolean; adminSpace?: boolean }) {
  const { t, lang } = useI18n()
  // Verre partout sauf dans l'administration (App.tsx ne pose .st-glass que hors de l'administration)
  const glass = !adminSpace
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
  // Pastille de l'écran affiché (verre) : une seule pastille, dessinée par glass.css sous le lien actif, qui glisse d'un
  // lien à l'autre. Position recalculée quand l'écran, la langue ou la largeur des liens changent.
  const navRef = useRef<HTMLUListElement>(null)
  useLayoutEffect(() => {
    const nav = navRef.current
    if (!glass || !nav) return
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
  }, [glass, screen, lang, links.length])

  const onKeyDown = (event: KeyboardEvent) => {
    // Le menu du compte gère son propre Échap (il est fermé ici si l'événement lui revient)
    if (event.key !== 'Escape' || !menuOpen || event.defaultPrevented) return
    setMenuOpen(false)
    toggler.current?.focus()
  }

  return (
    <header className={`st-header sticky-top${glass ? ' st-header--glass' : ''}`} ref={header} onKeyDown={onKeyDown}>
      <nav className={glass ? 'navbar navbar-expand' : 'navbar navbar-expand-xl'} aria-label={t('Main navigation')}>
        <div className={`container-xxl${glass ? ' st-app-header' : ''}`}>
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
            <div className={`${glass ? 'd-flex' : 'd-none d-sm-flex'} align-items-center gap-1 gap-sm-2`}>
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
            {!glass && (
              <button ref={toggler} className="navbar-toggler st-icon-btn" type="button"
                      aria-controls={navId} aria-expanded={menuOpen} aria-label={t('Menu')}
                      onClick={() => setMenuOpen((open) => !open)}>
                <span className="navbar-toggler-icon" />
              </button>
            )}
          </div>

          <div className={glass ? 'navbar-collapse st-app-header__links' : `collapse navbar-collapse${menuOpen ? ' show' : ''}`} id={navId}>
            <ul className={glass ? 'navbar-nav mx-auto st-app-header__nav' : 'navbar-nav mx-auto'} ref={navRef}>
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
            {!glass && (
              <div className="st-menu-prefs d-flex d-sm-none align-items-center gap-2">
                <Preferences selectId="st-lang-select-menu" theme={theme} onToggleTheme={toggleTheme} />
              </div>
            )}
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
