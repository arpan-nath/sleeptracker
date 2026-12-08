// src/shell/AppHeader.tsx — en-tête du client React (issue #86), même structure et mêmes classes que _Header.cshtml :
// logo, liens de navigation, langue, thème, menu du compte.
// En-tête en verre dans les espaces React, sauf l'accueil qui garde une version opaque au-dessus de ses photos.
// La navigation défile sous le logo aux largeurs réduites (glass/glass.css), y compris dans l'espace admin.
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { useI18n } from '../i18n/context'
import { languages, type Language } from '../i18n/messages'
import { appRoutes, followLink, isAdminScreen, type Screen } from '../router'
import { currentTheme, setTheme, type Theme } from '../theme'
import { adminNavItems, navItems, publicNavItems } from './navigation'
import UserMenu from './UserMenu'
import { useScrollableNav } from './useScrollableNav'

const languageNames: Record<Language, string> = {
  fr: 'Français',
  en: 'English',
  es: 'Español',
}

export default function AppHeader({ screen, publicMode = false, adminSpace = false, glass = true }: { screen: Screen; publicMode?: boolean; adminSpace?: boolean; glass?: boolean }) {
  const { t, lang } = useI18n()
  const links = adminSpace ? adminNavItems
    : publicMode ? publicNavItems.filter(item => item.key === 'articles' || item.key === 'equipment') : navItems
  const compact = links.length <= 3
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

  useEffect(() => {
    const onScroll = () => setScrolled(window.scrollY > 8)
    onScroll()
    window.addEventListener('scroll', onScroll, { passive: true })
    return () => window.removeEventListener('scroll', onScroll)
  }, [])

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
      if (nav.getAttribute('data-st-pill') !== 'ready') {
        nav.setAttribute('data-st-pill', '')
        cancelAnimationFrame(frame)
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

  const headerClass = [
    'st-header sticky-top',
    glass ? 'st-header--glass' : 'st-header--solid',
    compact ? 'st-header--compact' : '',
    adminSpace ? 'st-header--admin' : '',
    scrolled ? 'is-scrolled' : '',
  ].filter(Boolean).join(' ')
  // Depuis l'accueil public ou une 404, la connexion / inscription mène au tableau de bord (/app/) plutôt que de renvoyer à la vitrine
  const authReturn = encodeURIComponent(
    screen === 'home' || screen === 'notFound' ? appRoutes.dashboard : window.location.pathname + window.location.search,
  )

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
            <div className="st-prefs">
              <Preferences theme={theme} onToggleTheme={toggleTheme} />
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
                const active = (item.key === 'admin' && isAdminScreen(screen)) || !!item.screens?.includes(screen)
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
              {/* < md : « Inscription » quitte la barre (place à « Connexion ») et reste accessible ici */}
              {publicMode && (
                <li className="nav-item d-md-none">
                  <a className="nav-link" href={'/Identity/Account/Register?returnUrl=' + authReturn}>{t('Sign up')}</a>
                </li>
              )}
            </ul>
          </div>
        </div>
      </nav>
    </header>
  )
}

/** Langue (menu déroulant thématisé) et thème : regroupés dans une capsule compacte. */
function Preferences({ theme, onToggleTheme }: { theme: Theme; onToggleTheme: () => void }) {
  const { t, lang, setLang } = useI18n()
  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)
  const toggle = useRef<HTMLButtonElement>(null)
  const menuId = useId()

  useEffect(() => {
    if (!open) return
    const outside = (event: Event) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false)
    }
    document.addEventListener('pointerdown', outside)
    document.addEventListener('focusin', outside)
    return () => {
      document.removeEventListener('pointerdown', outside)
      document.removeEventListener('focusin', outside)
    }
  }, [open])

  const items = () => [...(root.current?.querySelectorAll<HTMLElement>('.dropdown-item') ?? [])]
  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key === 'Escape' && open) {
      event.preventDefault()
      setOpen(false)
      toggle.current?.focus()
    } else if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault()
      const step = event.key === 'ArrowDown' ? 1 : -1
      if (!open) {
        setOpen(true)
        requestAnimationFrame(() => (step > 0 ? items()[0] : items().at(-1))?.focus())
      } else {
        const list = items()
        const index = list.indexOf(document.activeElement as HTMLElement)
        list[(index + step + list.length) % list.length]?.focus()
      }
    }
  }

  return (
    <>
      <div className="dropdown st-lang" ref={root} onKeyDown={onKeyDown}>
        <button
          ref={toggle}
          id="st-lang-select"
          type="button"
          className={`btn st-lang__toggle${open ? ' show' : ''}`}
          aria-expanded={open}
          aria-controls={menuId}
          aria-label={`${t('Language')}: ${languageNames[lang]}`}
          onClick={() => setOpen((value) => !value)}
        >
          <span className="st-lang__code">{lang.toUpperCase()}</span>
          <svg className="st-lang__chevron" width="14" height="14" viewBox="0 0 24 24" fill="none"
               stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
            <path d="m6 9 6 6 6-6" />
          </svg>
        </button>
        <ul id={menuId} className={`dropdown-menu dropdown-menu-end st-dropdown st-dropdown--animated st-lang__menu${open ? ' show' : ''}`}
            data-bs-popper="static" aria-hidden={!open}>
          {languages.map((l) => {
            const active = l === lang
            return (
              <li key={l}>
                <button
                  type="button"
                  lang={l}
                  className={`dropdown-item st-lang__item${active ? ' active' : ''}`}
                  aria-current={active ? 'true' : undefined}
                  onClick={() => {
                    setLang(l)
                    setOpen(false)
                    toggle.current?.focus()
                  }}
                >
                  <span className="st-lang__item-code">{l.toUpperCase()}</span>
                  <span className="st-lang__item-name">{languageNames[l]}</span>
                  {active && (
                    <svg className="st-lang__check" width="16" height="16" viewBox="0 0 24 24" fill="none"
                         stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <path d="M20 6 9 17l-5-5" />
                    </svg>
                  )}
                </button>
              </li>
            )
          })}
        </ul>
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
