// src/App.tsx — coque du client React : en-tête réduit (logo, langue, thème) et tableau de bord.
// Les autres pages restent dans l'app Razor (hors périmètre de l'issue #44).
import { useEffect, useState } from 'react'
import Dashboard from './dashboard/Dashboard'
import { backendRoutes } from './dashboard/routes'
import { useI18n } from './i18n/context'
import { languages, type Language } from './i18n/messages'
import { currentTheme, setTheme, type Theme } from './theme'

export default function App() {
  const { t } = useI18n()

  useEffect(() => {
    document.title = `${t('Dashboard')} - SleepTrack`
  }, [t])

  return (
    <>
      <a className="visually-hidden-focusable st-skip" href="#main">{t('Skip to content')}</a>
      <AppHeader />
      <main id="main" tabIndex={-1}>
        <Dashboard />
      </main>
    </>
  )
}

function AppHeader() {
  const { t, lang, setLang } = useI18n()
  const [theme, setThemeState] = useState<Theme>(currentTheme)

  const toggleTheme = () => {
    const next = theme === 'dark' ? 'light' : 'dark'
    setTheme(next)
    setThemeState(next)
  }

  return (
    <header className="st-header sticky-top">
      <nav className="navbar" aria-label={t('Main navigation')}>
        <div className="container-xxl">
          <a className="navbar-brand st-brand" href={backendRoutes.home}>
            <span className="st-brand__icon" aria-hidden="true">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2"
                   strokeLinecap="round" strokeLinejoin="round">
                <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
              </svg>
            </span>
            <span className="st-brand__name">SleepTrack</span>
          </a>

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
