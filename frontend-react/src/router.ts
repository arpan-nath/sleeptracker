// src/router.ts — navigation du client React entre ses écrans, sans rechargement (history.pushState).
// Écrans : tableau de bord, suivi, habitudes, rapports, crédits, profil, candidature rédacteur, articles et matériel public.
import { useEffect, useState, type MouseEvent } from 'react'

const base = import.meta.env.BASE_URL // « /app/ »

/** Liste des articles, filtrée par type et par tag (adresse partageable, comme /Articles?type=&tag=). */
function articlesUrl(filters: { type?: number | null; tag?: number | null } = {}): string {
  const query = new URLSearchParams()
  if (filters.type != null) query.set('type', String(filters.type))
  if (filters.tag != null) query.set('tag', String(filters.tag))
  const search = query.toString()
  return `${base}articles${search ? `?${search}` : ''}`
}

export const appRoutes = {
  home: base + 'home',
  privacy: base + 'privacy',
  equipment: base + 'equipment',
  reports: base + 'reports',
  filteredEquipment: equipmentUrl,
  dashboard: base,
  tracking: `${base}tracking`,
  editNight: (id: number) => `${base}tracking?edit=${id}`,
  habits: `${base}habits`,
  editDay: (id: number) => `${base}habits?edit=${id}`,
  credits: `${base}credits`,
  profile: `${base}profile`,
  // Réglages du compte (issue #86) ; la double authentification reste dans les pages Identity
  accountPassword: `${base}account/password`,
  accountTwoFactor: `${base}account/two-factor`,
  accountData: `${base}account/data`,
  // Assistance (issue #109) : demandes de l'utilisateur, nouvelle demande (rapport joint facultatif), fil
  accountSupport: `${base}account/support`,
  newSupportRequest: (reportId?: number) => `${base}account/support/new${reportId ? `?reportId=${reportId}` : ''}`,
  supportRequest: (id: number) => `${base}account/support/${id}`,
  writerApplication: `${base}writer-application`,
  // Espace rédacteur (issue #86)
  writerArticles: `${base}writer/articles`,
  newWriterArticle: `${base}writer/articles/new`,
  writerArticle: (id: number) => `${base}writer/articles/${id}`,
  editWriterArticle: (id: number) => `${base}writer/articles/${id}/edit`,
  // Administration (issue #86) : espace séparé, ouvert selon les rôles relus par le serveur
  admin: `${base}admin`,
  adminWriterApplications: `${base}admin/writer-applications`,
  adminWriterApplication: (id: number, accept = false) => `${base}admin/writer-applications/${id}${accept ? '/accept' : ''}`,
  adminAudit: `${base}admin/audit`,
  adminSupport: (status?: string) => `${base}admin/support${status ? `?status=${status}` : ''}`,
  adminSupportRequest: (id: number) => `${base}admin/support/${id}`,
  adminUsers: `${base}admin/users`,
  newAdminUser: `${base}admin/users/new`,
  adminUser: (id: string) => `${base}admin/users/${encodeURIComponent(id)}`,
  adminEquipment: `${base}admin/equipment`,
  newAdminProduct: `${base}admin/equipment/new`,
  adminProduct: (id: number, action: 'edit' | 'delete') => `${base}admin/equipment/${id}/${action}`,
  adminArticles: `${base}admin/articles`,
  newAdminArticle: `${base}admin/articles/new`,
  adminArticle: (id: number, action: 'edit' | 'review' | 'delete' | 'comments') => `${base}admin/articles/${id}/${action}`,
  articles: articlesUrl(),
  filteredArticles: articlesUrl,
  article: (slug: string) => `${base}articles/${encodeURIComponent(slug)}`,
} as const

function equipmentUrl(categoryIds: number[] = []): string {
  const query = new URLSearchParams()
  categoryIds.forEach((id) => query.append('categoryIds', String(id)))
  const search = query.toString()
  return appRoutes.equipment + (search ? '?' + search : '')
}

export type Screen = 'home' | 'privacy' | 'dashboard' | 'tracking' | 'habits' | 'reports' | 'credits' | 'profile' | 'accountPassword' | 'accountTwoFactor' | 'accountData' | 'accountSupport' | 'accountSupportNew' | 'accountSupportRequest' | 'writerApplication' | 'writerArticles' | 'writerArticleNew' | 'writerArticle' | 'writerArticleEdit' | 'articles' | 'article' | 'equipment' | 'notFound' | AdminScreen

/** Écrans de l'administration : en-tête, menu et pied de page de l'espace administratif. */
export type AdminScreen = 'adminSupport' | 'adminSupportRequest' | 'adminWriterApplications' | 'adminWriterApplication' | 'adminWriterApplicationAccept' | 'adminAudit' | 'adminUsers' | 'adminUserNew' | 'adminUser' | 'adminEquipment' | 'adminProductNew' | 'adminProductEdit' | 'adminProductDelete' | 'admin' | 'adminArticles' | 'adminArticleNew' | 'adminArticleEdit' | 'adminArticleReview' | 'adminArticleDelete' | 'adminArticleComments'
export const isAdminScreen = (screen: Screen): screen is AdminScreen => screen.startsWith('admin')

export function screenOf(pathname: string): Screen {
  const path = pathname.replace(/\/+$/, '')
  if (path === appRoutes.home) return 'home'
  if (path === appRoutes.privacy) return 'privacy'
  if (path === appRoutes.tracking) return 'tracking'
  if (path === appRoutes.habits) return 'habits'
  if (path === appRoutes.reports) return 'reports'
  if (path === appRoutes.credits) return 'credits'
  if (path === appRoutes.profile) return 'profile'
  if (path === appRoutes.accountPassword) return 'accountPassword'
  if (path === appRoutes.accountTwoFactor) return 'accountTwoFactor'
  if (path === appRoutes.accountData) return 'accountData'
  if (path === appRoutes.accountSupport) return 'accountSupport'
  if (path === `${appRoutes.accountSupport}/new`) return 'accountSupportNew'
  if (supportRequestIdOf(path) !== null) return 'accountSupportRequest'
  if (path === appRoutes.writerApplication) return 'writerApplication'
  if (path === appRoutes.writerArticles) return 'writerArticles'
  if (path === appRoutes.newWriterArticle) return 'writerArticleNew'
  if (writerArticleIdOf(path) !== null) return path.endsWith('/edit') ? 'writerArticleEdit' : 'writerArticle'
  if (path === appRoutes.articles) return 'articles'
  if (path === appRoutes.equipment) return 'equipment'
  if (path === appRoutes.adminWriterApplications) return 'adminWriterApplications'
  if (adminWriterApplicationIdOf(path) !== null) return path.endsWith('/accept') ? 'adminWriterApplicationAccept' : 'adminWriterApplication'
  if (path === appRoutes.adminAudit) return 'adminAudit'
  if (path === appRoutes.adminSupport()) return 'adminSupport'
  if (adminSupportRequestIdOf(path) !== null) return 'adminSupportRequest'
  if (path === appRoutes.adminUsers) return 'adminUsers'
  if (path === appRoutes.newAdminUser) return 'adminUserNew'
  if (adminUserIdOf(path) !== null) return 'adminUser'
  if (path === appRoutes.admin) return 'admin'
  if (path === appRoutes.adminEquipment) return 'adminEquipment'
  if (path === appRoutes.newAdminProduct) return 'adminProductNew'
  if (adminProductIdOf(path) !== null) return path.endsWith('/delete') ? 'adminProductDelete' : 'adminProductEdit'
  if (path === appRoutes.adminArticles) return 'adminArticles'
  if (path === appRoutes.newAdminArticle) return 'adminArticleNew'
  if (adminArticleIdOf(path) !== null) return path.endsWith('/review') ? 'adminArticleReview' : path.endsWith('/delete') ? 'adminArticleDelete' : path.endsWith('/comments') ? 'adminArticleComments' : 'adminArticleEdit'
  if (articleSlugOf(path)) return 'article'
  if (path === appRoutes.dashboard.replace(/\/+$/, '')) return 'dashboard'
  // Adresse inconnue : page 404, comme Home/StatusCode dans Razor
  return 'notFound'
}

/** Identifiant de la demande d'assistance de l'utilisateur (/app/account/support/{id}), ou null. */
export function supportRequestIdOf(pathname: string): number | null {
  const match = /\/account\/support\/(\d+)\/?$/.exec(pathname)
  return match ? Number(match[1]) : null
}

/** Identifiant de la demande ouverte dans la file du support (/app/admin/support/{id}), ou null. */
export function adminSupportRequestIdOf(pathname: string): number | null {
  const match = /\/admin\/support\/(\d+)\/?$/.exec(pathname)
  return match ? Number(match[1]) : null
}

/** Identifiant de l'article du rédacteur (/app/writer/articles/{id} ou …/{id}/edit), ou null. */
export function writerArticleIdOf(pathname: string): number | null {
  const match = /\/writer\/articles\/(\d+)(\/edit)?\/?$/.exec(pathname)
  return match ? Number(match[1]) : null
}

/** Slug de l'article affiché (/app/articles/{slug}), ou null. */
export function articleSlugOf(pathname: string): string | null {
  const prefix = `${appRoutes.articles}/`
  const path = pathname.replace(/\/+$/, '')
  if (!path.startsWith(prefix)) return null
  const slug = path.slice(prefix.length)
  if (!slug || slug.includes('/')) return null
  try {
    return decodeURIComponent(slug)
  } catch {
    return null
  }
}

/** Événement émis sur window par navigate() (history.pushState n'en émet aucun). */
export const navigationEvent = 'st-navigate'

/** Change d'écran (ou de paramètres) sans recharger la page. */
export function navigate(url: string, { replace = false } = {}): void {
  if (replace) window.history.replaceState(null, '', url)
  else window.history.pushState(null, '', url)
  window.dispatchEvent(new Event(navigationEvent))
}

/** Clic sur un lien interne : navigation sans rechargement, sauf ouverture dans un nouvel onglet (Ctrl, ⌘, Maj, clic du milieu). */
export function followLink(event: MouseEvent<HTMLAnchorElement>, url: string): void {
  if (event.defaultPrevented || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || event.button !== 0) return
  event.preventDefault()
  navigate(url)
}

/** Adresse courante (chemin + paramètres), mise à jour par navigate() et par les boutons précédent / suivant. */
export function useLocation(): { pathname: string; search: string } {
  const read = () => ({ pathname: window.location.pathname, search: window.location.search })
  const [location, setLocation] = useState(read)
  useEffect(() => {
    const update = () => setLocation(read())
    window.addEventListener('popstate', update)
    window.addEventListener(navigationEvent, update)
    return () => {
      window.removeEventListener('popstate', update)
      window.removeEventListener(navigationEvent, update)
    }
  }, [])
  return location
}

export function adminArticleIdOf(pathname: string): number | null {
  const match = /\/admin\/articles\/(\d+)\/(edit|review|delete|comments)\/?$/.exec(pathname)
  return match ? Number(match[1]) : null
}

/** Retour limité à la liste React : pas de redirection fournie arbitrairement par l'adresse. */
export function adminArticleReturn(search: string): string {
  const value = new URLSearchParams(search).get('returnTo')
  return value && (value === appRoutes.adminArticles || value.startsWith(appRoutes.adminArticles + '?')) ? value : appRoutes.adminArticles
}

export function adminProductIdOf(pathname: string): number | null {
  const match = /\/admin\/equipment\/(\d+)\/(edit|delete)\/?$/.exec(pathname)
  return match ? Number(match[1]) : null
}
export function adminEquipmentReturn(search: string): string {
  const value = new URLSearchParams(search).get('returnTo')
  return value && (value === appRoutes.adminEquipment || value.startsWith(appRoutes.adminEquipment + '?')) ? value : appRoutes.adminEquipment
}

export function adminUserIdOf(pathname: string): string | null {
  const prefix = appRoutes.adminUsers + '/'
  if (!pathname.startsWith(prefix)) return null
  const id = pathname.slice(prefix.length)
  if (!id || id === 'new' || id.includes('/')) return null
  try { return decodeURIComponent(id) } catch { return null }
}
export function adminUsersReturn(search: string): string {
  const value = new URLSearchParams(search).get('returnTo')
  return value && [appRoutes.adminUsers, appRoutes.adminAudit].some(route => value === route || value.startsWith(route + '?')) ? value : appRoutes.adminUsers
}

export function adminWriterApplicationIdOf(pathname: string): number | null {
  const match = /\/admin\/writer-applications\/(\d+)(\/accept)?\/?$/.exec(pathname)
  return match ? Number(match[1]) : null
}
export function adminWriterApplicationsReturn(search: string): string {
  const value = new URLSearchParams(search).get('returnTo')
  return value && (value === appRoutes.adminWriterApplications || value.startsWith(appRoutes.adminWriterApplications + '?')) ? value : appRoutes.adminWriterApplications
}
