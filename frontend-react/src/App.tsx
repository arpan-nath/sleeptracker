// src/App.tsx — coque du client React : en-tête (src/shell/AppHeader.tsx), l'écran courant et le pied de page.
<<<<<<< HEAD
<<<<<<< HEAD
<<<<<<< HEAD
<<<<<<< HEAD
// Écrans : tableau de bord (/app/, issue #44), suivi du sommeil (/app/tracking, issue #61) et habitudes (/app/habits, issue #62) ; navigation sans
<<<<<<< HEAD
// rechargement (src/router.ts). Les autres pages restent dans l'app Razor.
import { lazy, Suspense, useEffect, useLayoutEffect, useRef, useState } from 'react'
import { apiFetch } from './api/apiFetch'
import { backendRoutes } from './dashboard/routes'
import SkyBackdrop from './glass/SkyBackdrop'
import { useScreenEntrance } from './glass/useScreenEntrance'
=======
// rechargement (src/router.ts). Les autres pages restent dans l'app Razor, liées depuis le menu et le pied de page (issue #86).
=======
// Écrans : tableau de bord, suivi du sommeil, habitudes, articles et matériel public ; navigation sans rechargement
=======
// Écrans : tableau de bord, suivi du sommeil, habitudes, crédits, articles et matériel public ; navigation sans rechargement
>>>>>>> e9c5109 (feature : migre la liste et le détail des crédit vers le client React (#86) et la correction du menu dans la page matériel)
=======
// Écrans : tableau de bord, suivi du sommeil, habitudes, rapports, crédits, articles et matériel public ; navigation sans rechargement
>>>>>>> e70cd92 (feature : migre la liste et le détail des rapports vers le client React (#86))
=======
// Écrans : tableau de bord, suivi du sommeil, habitudes, rapports, crédits, profil, candidature, articles et matériel public ; navigation sans rechargement
>>>>>>> bd1be86 (feature : migre la liste et le détail du profil et de la demande pour devenir rédacteur vers le client React (#86))
// (src/router.ts). Les pages qui ne sont pas encore migrées restent dans l'app Razor.
>>>>>>> 3053343 (feature : migre la liste et le détail des matériel vers le client React (#86))
import { lazy, Suspense, useEffect, useRef } from 'react'
>>>>>>> 32ed48f (Migration du menu de compte, liens Rapports, Articles, Matériel et pied de page)
import { useI18n } from './i18n/context'
import type { MessageKey } from './i18n/messages'
import { screenOf, useLocation, type Screen } from './router'
import ScreenLoadError, { appStatusId, ScreenLoading } from './ScreenLoadError'
import AppFooter from './shell/AppFooter'
import AppHeader from './shell/AppHeader'

// Chaque écran est un fichier JS séparé, téléchargé à sa première ouverture (issue #69) : Chart.js ne vient qu'avec
// le tableau de bord, SignalR qu'avec un écran qui l'utilise, et le premier chargement ne contient que la coque.
const Dashboard = lazy(() => import('./dashboard/Dashboard'))
const Tracking = lazy(() => import('./tracking/Tracking'))
const Habits = lazy(() => import('./habits/Habits'))
const Reports = lazy(() => import('./reports/Reports'))
const Credits = lazy(() => import('./credits/Credits'))
const Profile = lazy(() => import('./profile/Profile'))
const WriterApplication = lazy(() => import('./writer-application/WriterApplication'))
const ArticleList = lazy(() => import('./articles/ArticleList'))
const ArticleDetail = lazy(() => import('./articles/ArticleDetail'))
const Equipment = lazy(() => import('./equipment/Equipment'))

// title : titre de l'onglet ; heading : le <h1> de l'écran, repris par le chargement et l'échec de chargement (issue #69).
// Les liens du menu sont dans src/shell/navigation.ts.
const screens: Array<{ screen: Screen; title: MessageKey; heading: MessageKey }> = [
  { screen: 'dashboard', title: 'Dashboard', heading: 'My dashboard' },
  { screen: 'tracking', title: 'Sleep tracking', heading: 'Sleep tracking' },
  { screen: 'habits', title: 'My habits', heading: 'My habits' },
  { screen: 'reports', title: 'My reports', heading: 'Sleep reports' },
  { screen: 'credits', title: 'My credits', heading: 'My credits' },
  { screen: 'profile', title: 'My profile', heading: 'My profile' },
  { screen: 'writerApplication', title: 'Become a writer', heading: 'Become a writer' },
  { screen: 'articles', title: 'Articles', heading: 'Articles' },
  { screen: 'equipment', title: 'Equipment for better sleep', heading: 'Equipment for better sleep' },
  // Le titre de l'onglet devient celui de l'article une fois chargé (ArticleDetail)
  { screen: 'article', title: 'Articles', heading: 'Articles' },
]

function ScreenContent({ screen }: { screen: Screen }) {
  switch (screen) {
    case 'tracking': return <Tracking />
    case 'habits': return <Habits />
    case 'reports': return <Reports />
    case 'credits': return <Credits />
    case 'profile': return <Profile />
    case 'writerApplication': return <WriterApplication />
    case 'articles': return <ArticleList />
    case 'article': return <ArticleDetail />
    case 'equipment': return <Equipment />
    default: return <Dashboard />
  }
}

export default function App({ publicMode = false }: { publicMode?: boolean }) {
  const { t } = useI18n()
  const { pathname } = useLocation()
  const screen = screenOf(pathname)
  const current = screens.find((s) => s.screen === screen)!
  // Chaque article est une page à part (son propre état, retour en haut) ; les filtres de la liste, non
  const page = screen === 'article' ? pathname : screen

  // Le détail d'un article donne lui-même son titre (celui de l'article, une fois chargé)
  useEffect(() => {
    if (screen !== 'article') document.title = `${t(current.title)} - SleepTrack`
  }, [t, current, screen])

  // Changement de page : retour en haut et focus sur le contenu, comme après un chargement de page
  const previous = useRef(page)
  useEffect(() => {
    if (previous.current === page) return
    previous.current = page
    window.scrollTo(0, 0)
    document.getElementById('main')?.focus({ preventScroll: true })
  }, [page])

  // Essai « verre » : entrée animée de chaque écran (titre, puis cartes), comme dans la vidéo de référence
  const mainRef = useRef<HTMLElement>(null)
  useScreenEntrance(mainRef, screen)

  return (
    <>
      <a className="visually-hidden-focusable st-skip" href="#main">{t('Skip to content')}</a>
<<<<<<< HEAD
      {/* Essai « verre » (option B) : fond photo selon l'heure, commun aux écrans ; .st-glass sur <main> (glass/glass.css) */}
      <SkyBackdrop />
      <AppHeader screen={screen} />
=======
      <AppHeader screen={screen} publicMode={publicMode} />
>>>>>>> 3053343 (feature : migre la liste et le détail des matériel vers le client React (#86))
      {/* Annonce « Chargement… » d'un écran chargé à la demande (remplie par ScreenLoading) */}
      <p id={appStatusId} className="visually-hidden" role="status" />
      <main id="main" className="st-glass" tabIndex={-1} ref={mainRef}>
        {/* key : un échec de chargement ne bloque que l'écran concerné ; changer d'écran repart de zéro */}
        <ScreenLoadError key={page} heading={current.heading}>
          <Suspense fallback={<ScreenLoading heading={current.heading} />}>
            <ScreenContent screen={screen} />
          </Suspense>
        </ScreenLoadError>
      </main>
      <AppFooter publicMode={publicMode} />
    </>
  )
}
<<<<<<< HEAD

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

  // Pastille de l'écran actif (essai « verre ») : une seule pastille, dessinée par glass.css sous le lien actif, qui glisse
  // d'un lien à l'autre. Position recalculée quand l'écran, la langue ou la largeur des liens changent.
  const navRef = useRef<HTMLUListElement>(null)
  useLayoutEffect(() => {
    const nav = navRef.current
    if (!nav) return
    let frame = 0
    const place = () => {
      const active = nav.querySelector<HTMLElement>('.nav-link.active')
      if (!active) { nav.removeAttribute('data-st-pill'); return }
      nav.style.setProperty('--st-pill-x', `${active.offsetLeft}px`)
      nav.style.setProperty('--st-pill-w', `${active.offsetWidth}px`)
      // Première position sans glissement ; ensuite seulement, la pastille glisse
      if (!nav.hasAttribute('data-st-pill')) {
        nav.setAttribute('data-st-pill', '')
        frame = requestAnimationFrame(() => nav.setAttribute('data-st-pill', 'ready'))
      }
      // Téléphone : la pilule défile ; le lien actif reste visible
      if (nav.scrollWidth > nav.clientWidth) active.scrollIntoView({ block: 'nearest', inline: 'nearest' })
    }
    place()
    const observer = new ResizeObserver(place)
    observer.observe(nav)
    return () => {
      observer.disconnect()
      cancelAnimationFrame(frame)
    }
  }, [screen, lang, canAdmin])

  const toggleTheme = () => {
    const next = theme === 'dark' ? 'light' : 'dark'
    setTheme(next)
    setThemeState(next)
  }

  return (
    // st-header--glass : menu en verre (essai, option B), stylé par glass/glass.css
    <header className="st-header st-header--glass sticky-top">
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
          <ul className="navbar-nav flex-row st-app-header__nav" ref={navRef}>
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
=======
>>>>>>> 32ed48f (Migration du menu de compte, liens Rapports, Articles, Matériel et pied de page)
