// src/App.tsx — coque du client React : en-tête réduit (logo, écrans React, langue, thème) et l'écran courant.
// Écrans : tableau de bord (/app/, issue #44), suivi du sommeil (/app/tracking, issue #61) et habitudes (/app/habits, issue #62) ; navigation sans
// rechargement (src/router.ts). Les autres pages restent dans l'app Razor.
import { lazy, Suspense, useEffect, useRef, useState } from 'react'
import { apiFetch } from './api/apiFetch'
import { backendRoutes } from './dashboard/routes'
import { useI18n } from './i18n/context'
import { languages, type Language, type MessageKey } from './i18n/messages'
import { appRoutes, followLink, screenOf, useLocation, type Screen } from './router'
import ScreenLoadError, { appStatusId, ScreenLoading } from './ScreenLoadError'
import { currentTheme, setTheme, type Theme } from './theme'

// Chaque écran est un fichier JS séparé, téléchargé à sa première ouverture (issue #69) : Chart.js ne vient qu'avec
// le tableau de bord, SignalR qu'avec un écran qui l'utilise, et le premier chargement ne contient que la coque.
const Dashboard = lazy(() => import('./dashboard/Dashboard'))
const Tracking = lazy(() => import('./tracking/Tracking'))
const Habits = lazy(() => import('./habits/Habits'))

// heading : le <h1> de l'écran, repris par le chargement et l'échec de chargement (issue #69)
const screens: Array<{ screen: Screen; href: string; label: MessageKey; title: MessageKey; heading: MessageKey }> = [
  { screen: 'dashboard', href: appRoutes.dashboard, label: 'Dashboard', title: 'Dashboard', heading: 'My dashboard' },
  { screen: 'tracking', href: appRoutes.tracking, label: 'Sleep Log', title: 'Sleep tracking', heading: 'Sleep tracking' },
  { screen: 'habits', href: appRoutes.habits, label: 'Daily Habits', title: 'My habits', heading: 'My habits' },
]

export default function App() {
  const { t } = useI18n()
  const { pathname } = useLocation()
  const screen = screenOf(pathname)
  const current = screens.find((s) => s.screen === screen)!

  useEffect(() => {
    document.title = `${t(current.title)} - SleepTrack`
  }, [t, current])

  // Changement d'écran : retour en haut de page et focus sur le contenu, comme après un chargement de page
  const previous = useRef(screen)
  useEffect(() => {
    if (previous.current === screen) return
    previous.current = screen
    window.scrollTo(0, 0)
    document.getElementById('main')?.focus({ preventScroll: true })
  }, [screen])

  return (
    <>
      <a className="visually-hidden-focusable st-skip" href="#main">{t('Skip to content')}</a>
      <AppHeader screen={screen} />
      {/* Annonce « Chargement… » d'un écran chargé à la demande (remplie par ScreenLoading) */}
      <p id={appStatusId} className="visually-hidden" role="status" />
      <main id="main" tabIndex={-1}>
        {/* key : un échec de chargement ne bloque que l'écran concerné ; changer d'écran repart de zéro */}
        <ScreenLoadError key={screen} heading={current.heading}>
          <Suspense fallback={<ScreenLoading heading={current.heading} />}>
            {screen === 'tracking' ? <Tracking /> : screen === 'habits' ? <Habits /> : <Dashboard />}
          </Suspense>
        </ScreenLoadError>
      </main>
    </>
  )
}

function AppHeader({ screen }: { screen: Screen }) {
  const { t, lang, setLang } = useI18n()
  const [canAdmin, setCanAdmin] = useState(false)
  useEffect(() => {
    let active = true
    apiFetch<{ canAccessAdministration: boolean }>('/api/account/access')
      .then((access) => { if (active) setCanAdmin(access.canAccessAdministration) })
      .catch(() => { /* Les contrôles serveur restent la source de vérité ; ne pas afficher un droit inconnu. */ })
    return () => { active = false }
  }, [])
  const [theme, setThemeState] = useState<Theme>(currentTheme)

  const toggleTheme = () => {
    const next = theme === 'dark' ? 'light' : 'dark'
    setTheme(next)
    setThemeState(next)
  }

  return (
    <header className="st-header sticky-top">
      <nav className="navbar" aria-label={t('Main navigation')}>
        <div className="container-xxl st-app-header">
          <a className="navbar-brand st-brand" href={backendRoutes.home}>
            <span className="st-brand__icon" aria-hidden="true">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2"
                   strokeLinecap="round" strokeLinejoin="round">
                <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
              </svg>
            </span>
            <span className="st-brand__name">SleepTrack</span>
          </a>

          {/* Les écrans React ; les autres pages (articles, matériel…) restent liées depuis chaque écran */}
          <ul className="navbar-nav flex-row st-app-header__nav">
            {screens.map((s) => (
              <li className="nav-item" key={s.screen}>
                <a className={`nav-link${s.screen === screen ? ' active' : ''}`} href={s.href}
                   aria-current={s.screen === screen ? 'page' : undefined} onClick={(e) => followLink(e, s.href)}>
                  {t(s.label)}
                </a>
              </li>
            ))}
            {canAdmin && <li className="nav-item"><a className="nav-link" href="/Admin">{t('Admin')}</a></li>}
          </ul>

          <div className="st-header__actions d-flex align-items-center gap-2 ms-auto">
            <div className="st-lang">
              <label className="visually-hidden" htmlFor="st-lang-select">{t('Language')}</label>
              <select id="st-lang-select" className="form-select form-select-sm" value={lang}
                      onChange={(e) => setLang(e.target.value as Language)}>
                {languages.map((l) => <option key={l} value={l} lang={l}>{l.toUpperCase()}</option>)}
              </select>
            </div>
            <button type="button" className="btn st-icon-btn" aria-label={t('Dark mode')}
                    aria-pressed={theme === 'dark'} onClick={toggleTheme}>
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
          </div>
        </div>
      </nav>
    </header>
  )
}
