// src/App.tsx — coque du client React : en-tête (src/shell/AppHeader.tsx), l'écran courant et le pied de page.
// Écrans React : tableau de bord, suivi du sommeil, habitudes, rapports, crédits, profil,
// candidature rédacteur, articles et matériel ; navigation sans rechargement (src/router.ts).
// Les pages non migrées restent dans l’application Razor.
import { lazy, Suspense, useEffect, useRef } from 'react'
import { prefersReducedMotion } from './forms/formUtils'
import SkyBackdrop from './glass/SkyBackdrop'
import { useScreenEntrance } from './glass/useScreenEntrance'
import { useI18n } from './i18n/context'
import type { MessageKey } from './i18n/messages'
import { isAdminScreen, screenOf, useLocation, type AdminScreen, type Screen } from './router'
import ScreenLoadError, { appStatusId, ScreenLoading } from './ScreenLoadError'
import AppFooter from './shell/AppFooter'
import AppHeader from './shell/AppHeader'

// Chaque écran est un fichier JS séparé, téléchargé à sa première ouverture (issue #69) : Chart.js ne vient qu'avec
// le tableau de bord, SignalR qu'avec un écran qui l'utilise, et le premier chargement ne contient que la coque.
const AdminWriterApplications = lazy(() => import('./admin/AdminWriterApplications'))
const AdminWriterApplicationDetails = lazy(() => import('./admin/AdminWriterApplicationDetails'))
const AdminAudit = lazy(() => import('./admin/AdminAudit'))
const AdminSupport = lazy(() => import('./admin/AdminSupport'))
const AdminSupportRequest = lazy(() => import('./admin/AdminSupportRequest'))
const AdminUsers = lazy(() => import('./admin/AdminUsers'))
const AdminUserDetails = lazy(() => import('./admin/AdminUserDetails'))
const AdminUserCreate = lazy(() => import('./admin/AdminUserCreate'))
const AdminEquipment = lazy(() => import('./admin/AdminEquipment'))
const AdminEquipmentEditor = lazy(() => import('./admin/AdminEquipmentEditor'))
const AdminArticles = lazy(() => import('./admin/AdminArticles'))
const AdminArticleDecision = lazy(() => import('./admin/AdminArticleDecision'))
const AdminArticleComments = lazy(() => import('./admin/AdminArticleComments'))
const AdminOverview = lazy(() => import('./admin/AdminOverview'))
const AdminLayout = lazy(() => import('./admin/AdminLayout'))
const Home = lazy(() => import('./public/Home'))
const NotFound = lazy(() => import('./public/NotFound'))
const Privacy = lazy(() => import('./public/Privacy'))
const Dashboard = lazy(() => import('./dashboard/Dashboard'))
const Tracking = lazy(() => import('./tracking/Tracking'))
const Habits = lazy(() => import('./habits/Habits'))
const Reports = lazy(() => import('./reports/Reports'))
const Credits = lazy(() => import('./credits/Credits'))
const Profile = lazy(() => import('./profile/Profile'))
const AccountPassword = lazy(() => import('./profile/AccountPassword'))
const AccountTwoFactor = lazy(() => import('./profile/AccountTwoFactor'))
const AccountData = lazy(() => import('./profile/AccountData'))
const Support = lazy(() => import('./profile/Support'))
const SupportNew = lazy(() => import('./profile/SupportNew'))
const SupportRequest = lazy(() => import('./profile/SupportRequest'))
const WriterArticles = lazy(() => import('./writer/WriterArticles'))
const WriterArticleEditor = lazy(() => import('./writer/WriterArticleEditor'))
const WriterArticleDetails = lazy(() => import('./writer/WriterArticleDetails'))
const WriterApplication = lazy(() => import('./writer-application/WriterApplication'))
const ArticleList = lazy(() => import('./articles/ArticleList'))
const ArticleDetail = lazy(() => import('./articles/ArticleDetail'))
const Equipment = lazy(() => import('./equipment/Equipment'))

// title : titre de l'onglet ; heading : le <h1> de l'écran, repris par le chargement et l'échec de chargement (issue #69).
// Les liens du menu sont dans src/shell/navigation.ts.
const screens: Array<{ screen: Screen; title: MessageKey; heading: MessageKey }> = [
  { screen: 'adminWriterApplications', title: 'Writer applications', heading: 'Writer applications' },
  { screen: 'adminWriterApplication', title: 'Review application', heading: 'Review application' },
  { screen: 'adminWriterApplicationAccept', title: 'Accept application', heading: 'Accept application' },
  { screen: 'adminAudit', title: 'Audit log', heading: 'Audit log' },
  { screen: 'adminSupport', title: 'Support', heading: 'Support' },
  { screen: 'adminSupportRequest', title: 'Support', heading: 'Support' },
  { screen: 'adminUsers', title: 'Manage users', heading: 'Manage users' },
  { screen: 'adminUser', title: 'Manage account', heading: 'Manage account' },
  { screen: 'adminUserNew', title: 'Create account', heading: 'Create account' },
  { screen: 'adminEquipment', title: 'Manage equipment', heading: 'Manage equipment' },
  { screen: 'adminProductNew', title: 'New product', heading: 'New product' },
  { screen: 'adminProductEdit', title: 'Edit product', heading: 'Edit product' },
  { screen: 'adminProductDelete', title: 'Delete product', heading: 'Delete product' },
  { screen: 'adminArticles', title: 'Manage articles', heading: 'Manage articles' },
  { screen: 'adminArticleNew', title: 'New article', heading: 'New article' },
  { screen: 'adminArticleEdit', title: 'Edit article', heading: 'Edit article' },
  { screen: 'adminArticleReview', title: 'Review article', heading: 'Review article' },
  { screen: 'adminArticleDelete', title: 'Delete article', heading: 'Delete article' },
  { screen: 'adminArticleComments', title: 'Moderate comments', heading: 'Moderate comments' },
  { screen: 'admin', title: 'Administration', heading: 'Administration' },
  { screen: 'home', title: 'Home', heading: 'Home' },
  { screen: 'notFound', title: 'Page not found', heading: 'Page not found' },
  { screen: 'privacy', title: 'Privacy policy', heading: 'Privacy policy' },
  { screen: 'dashboard', title: 'Dashboard', heading: 'My dashboard' },
  { screen: 'tracking', title: 'Sleep tracking', heading: 'Sleep tracking' },
  { screen: 'habits', title: 'My habits', heading: 'My habits' },
  { screen: 'reports', title: 'My reports', heading: 'Sleep reports' },
  { screen: 'credits', title: 'My credits', heading: 'My credits' },
  { screen: 'profile', title: 'My profile', heading: 'My profile' },
  { screen: 'accountPassword', title: 'Password', heading: 'My account' },
  { screen: 'accountTwoFactor', title: 'Two-factor authentication', heading: 'My account' },
  { screen: 'accountData', title: 'My data', heading: 'My account' },
  { screen: 'accountSupport', title: 'Support', heading: 'My account' },
  { screen: 'accountSupportNew', title: 'New request', heading: 'My account' },
  { screen: 'accountSupportRequest', title: 'Support', heading: 'My account' },
  { screen: 'writerArticles', title: 'My articles', heading: 'My articles' },
  { screen: 'writerArticleNew', title: 'New article', heading: 'New article' },
  { screen: 'writerArticle', title: 'My articles', heading: 'My articles' },
  { screen: 'writerArticleEdit', title: 'Edit article', heading: 'Edit article' },
  { screen: 'writerApplication', title: 'Become a writer', heading: 'Become a writer' },
  { screen: 'articles', title: 'Articles', heading: 'Articles' },
  { screen: 'equipment', title: 'Equipment for better sleep', heading: 'Equipment for better sleep' },
  // Le titre de l'onglet devient celui de l'article une fois chargé (ArticleDetail)
  { screen: 'article', title: 'Articles', heading: 'Articles' },
]

function AdminScreenContent({ screen }: { screen: AdminScreen }) {
  switch (screen) {
    case 'adminWriterApplications': return <AdminWriterApplications />
    case 'adminWriterApplication': return <AdminWriterApplicationDetails />
    case 'adminWriterApplicationAccept': return <AdminWriterApplicationDetails accept />
    case 'adminAudit': return <AdminAudit />
    case 'adminSupport': return <AdminSupport />
    case 'adminSupportRequest': return <AdminSupportRequest />
    case 'adminUsers': return <AdminUsers />
    case 'adminUser': return <AdminUserDetails />
    case 'adminUserNew': return <AdminUserCreate />
    case 'adminEquipment': return <AdminEquipment />
    case 'adminProductNew':
    case 'adminProductEdit': return <AdminEquipmentEditor />
    case 'adminProductDelete': return <AdminEquipmentEditor remove />
    case 'adminArticles': return <AdminArticles />
    case 'adminArticleNew':
    case 'adminArticleEdit': return <WriterArticleEditor admin />
    case 'adminArticleReview': return <AdminArticleDecision />
    case 'adminArticleDelete': return <AdminArticleDecision remove />
    case 'adminArticleComments': return <AdminArticleComments />
    case 'admin': return <AdminOverview />
  }
}

function ScreenContent({ screen, publicMode }: { screen: Screen; publicMode: boolean }) {
  switch (screen) {
    case 'home': return <Home publicMode={publicMode} />
    case 'notFound': return <NotFound publicMode={publicMode} />
    case 'privacy': return <Privacy publicMode={publicMode} />
    case 'tracking': return <Tracking />
    case 'habits': return <Habits />
    case 'reports': return <Reports />
    case 'credits': return <Credits />
    case 'profile': return <Profile />
    case 'accountPassword': return <AccountPassword />
    case 'accountTwoFactor': return <AccountTwoFactor />
    case 'accountData': return <AccountData />
    case 'accountSupport': return <Support />
    case 'accountSupportNew': return <SupportNew />
    case 'accountSupportRequest': return <SupportRequest />
    case 'writerApplication': return <WriterApplication />
    case 'writerArticles': return <WriterArticles />
    case 'writerArticleNew':
    case 'writerArticleEdit': return <WriterArticleEditor />
    case 'writerArticle': return <WriterArticleDetails />
    case 'articles': return <ArticleList publicMode={publicMode} />
    case 'article': return <ArticleDetail publicMode={publicMode} />
    case 'equipment': return <Equipment publicMode={publicMode} />
    default: return <Dashboard />
  }
}

export default function App({ publicMode = false }: { publicMode?: boolean }) {
  const { t } = useI18n()
  const { pathname } = useLocation()
  const screen = screenOf(pathname)
  const current = screens.find((s) => s.screen === screen)!
  // Chaque article (public ou du rédacteur) est une page à part (son propre état, retour en haut) ; les filtres de la
  // liste, non
  const page = isAdminScreen(screen) || screen === 'article' || screen === 'writerArticle' || screen === 'writerArticleEdit' ? pathname : screen

  // Le détail d'un article donne lui-même son titre (celui de l'article, une fois chargé)
  useEffect(() => {
    if (screen !== 'article') document.title = `${t(current.title)} - SleepTrack`
  }, [t, current, screen])

  // Changement de page : retour en haut en douceur et focus sur le contenu, comme après un chargement de page
  const previous = useRef(page)
  useEffect(() => {
    if (previous.current === page) return
    previous.current = page
    if (window.scrollY > 0) {
      window.scrollTo({ top: 0, behavior: prefersReducedMotion() ? 'auto' : 'smooth' })
    }
    document.getElementById('main')?.focus({ preventScroll: true })
  }, [page])

  // La page d'accueil a ses propres ciels plein écran : pas de fond photo ni de panneau verre par-dessus
  const useGlass = screen !== 'home'

  // Entrée animée de chaque écran (titre, puis cartes) à chaque changement de page
  const mainRef = useRef<HTMLElement>(null)
  useScreenEntrance(mainRef, page, useGlass)

  const adminSpace = isAdminScreen(screen)

  return (
    <>
      <a className="visually-hidden-focusable st-skip" href="#main">{t('Skip to content')}</a>
      {useGlass && <SkyBackdrop />}
      <AppHeader adminSpace={adminSpace} screen={screen} publicMode={publicMode} glass={useGlass} />
      {/* Annonce « Chargement… » d'un écran chargé à la demande (remplie par ScreenLoading) */}
      <p id={appStatusId} className="visually-hidden" role="status" />
      <main id="main" className={useGlass ? 'st-glass' : undefined} tabIndex={-1} ref={mainRef}>
        {/* Espace admin : garde la barre latérale et le rapport IA montés entre les sections pour une navigation fluide */}
        {adminSpace ? (
          <ScreenLoadError key="admin-layout" heading={current.heading}>
            <Suspense fallback={<ScreenLoading heading={current.heading} />}>
              <AdminLayout screen={screen}>
                <ScreenLoadError key={page} heading={current.heading}>
                  <Suspense fallback={<ScreenLoading heading={current.heading} />}>
                    <AdminScreenContent screen={screen} />
                  </Suspense>
                </ScreenLoadError>
              </AdminLayout>
            </Suspense>
          </ScreenLoadError>
        ) : (
          /* key : un échec de chargement ne bloque que l'écran concerné ; changer d'écran repart de zéro */
          <ScreenLoadError key={page} heading={current.heading}>
            <Suspense fallback={<ScreenLoading heading={current.heading} />}>
              <ScreenContent screen={screen} publicMode={publicMode} />
            </Suspense>
          </ScreenLoadError>
        )}
      </main>
      <AppFooter adminSpace={adminSpace} publicMode={publicMode} />
    </>
  )
}
