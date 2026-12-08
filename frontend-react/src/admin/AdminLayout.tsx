// src/admin/AdminLayout.tsx — cadre de l'administration React (issue #86), comme Views/Shared/_AdminLayout.cshtml : menu
// latéral (onglets défilants sur téléphone) avec les sections ouvertes au compte, puis le contenu de l'écran.
// Les sections viennent de /api/account/access (rôles relus en base) ; chaque API refait ses propres contrôles.
import { useLayoutEffect, useRef, type ReactNode } from 'react'
import adminCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin.css?inline'
import { prefersReducedMotion } from '../forms/formUtils'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink, type AdminScreen } from '../router'
import { useAccountAccess, type AdminSections } from '../shell/accountAccess'
import { useSupportOpen } from '../shell/supportQueue'
import { usePageStyles } from '../usePageStyles'
import AdminAiReport from './AdminAiReport'

type Section = { key: string; href: string; label: MessageKey; icon: ReactNode; screens?: AdminScreen[]; visible: (s: AdminSections) => boolean }

// Icônes de _AdminLayout.cshtml : SVG 20 px, trait currentColor, décoratives
const svg = (children: ReactNode) => (
  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{children}</svg>
)

// Sections pas encore migrées : page Razor (sans « screens »), en attendant leur écran React
const sections: Section[] = [
  { key: 'overview', href: appRoutes.admin, label: 'Overview', screens: ['admin'], visible: () => true,
    icon: svg(<path d="M3 3h7v9H3zM14 3h7v5h-7zM14 12h7v9h-7zM3 16h7v5H3z" />) },
  { key: 'articles', href: appRoutes.adminArticles, screens: ['adminArticles', 'adminArticleNew', 'adminArticleEdit', 'adminArticleReview', 'adminArticleDelete', 'adminArticleComments'], label: 'Manage articles', visible: (s) => s.articles,
    icon: svg(<><path d="M14 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V9z" /><path d="M14 3v6h6M8 13h8M8 17h5" /></>) },
  { key: 'equipment', href: appRoutes.adminEquipment, screens: ['adminEquipment', 'adminProductNew', 'adminProductEdit', 'adminProductDelete'], label: 'Manage equipment', visible: (s) => s.equipment,
    icon: svg(<><path d="M21 8 12 3 3 8v8l9 5 9-5z" /><path d="m3 8 9 5 9-5M12 13v8" /></>) },
  { key: 'users', href: appRoutes.adminUsers, screens: ['adminUsers', 'adminUser', 'adminUserNew'], label: 'Manage users', visible: (s) => s.users,
    icon: svg(<><circle cx="9" cy="8" r="4" /><path d="M2 21a7 7 0 0 1 14 0M16 3.5a4 4 0 0 1 0 9M22 21a7 7 0 0 0-4-6.3" /></>) },
  { key: 'applications', href: appRoutes.adminWriterApplications, screens: ['adminWriterApplications', 'adminWriterApplication', 'adminWriterApplicationAccept'], label: 'Writer applications', visible: (s) => s.writerApplications,
    icon: svg(<><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z" /></>) },
  { key: 'support', href: appRoutes.adminSupport(), screens: ['adminSupport', 'adminSupportRequest'], label: 'Support', visible: (s) => s.support,
    icon: svg(<path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />) },
  { key: 'audit', href: appRoutes.adminAudit, screens: ['adminAudit'], label: 'Audit log', visible: (s) => s.audit,
    icon: svg(<><path d="M9 5H7a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-2" /><rect x="9" y="3" width="6" height="4" rx="1" /><path d="M9 12h6M9 16h4" /></>) },
]

export default function AdminLayout({ screen, children }: { screen: AdminScreen; children: ReactNode }) {
  usePageStyles(adminCss)
  const { t, lang } = useI18n()
  const access = useAccountAccess()
  const nav = useRef<HTMLElement>(null)
  const visible = sections.filter((s) => s.key === 'overview' || (access?.administration && s.visible(access.administration)))
  // Assistance (#109) : demandes qui attendent le support, en direct
  const supportOpen = useSupportOpen(!!access?.administration?.support)

  // Pastille active qui glisse entre les sections (verticalement sur ordinateur, horizontalement sur téléphone)
  // et garde l'onglet courant visible dans la barre défilante mobile sans toucher au focus.
  useLayoutEffect(() => {
    const element = nav.current
    if (!element) return
    let frame = 0
    const place = () => {
      const current = element.querySelector<HTMLElement>('.st-admin__link[aria-current]')
      if (!current) {
        element.removeAttribute('data-st-nav-pill')
        return
      }
      const link = current.getBoundingClientRect()
      const box = element.getBoundingClientRect()
      element.style.setProperty('--st-nav-x', `${link.left - box.left - element.clientLeft + element.scrollLeft}px`)
      element.style.setProperty('--st-nav-y', `${link.top - box.top - element.clientTop + element.scrollTop}px`)
      element.style.setProperty('--st-nav-w', `${link.width}px`)
      element.style.setProperty('--st-nav-h', `${link.height}px`)
      if (element.getAttribute('data-st-nav-pill') !== 'ready') {
        element.setAttribute('data-st-nav-pill', '')
        cancelAnimationFrame(frame)
        frame = requestAnimationFrame(() => element.setAttribute('data-st-nav-pill', 'ready'))
      }
      if (element.scrollWidth > element.clientWidth) {
        const target = Math.max(0, current.offsetLeft - element.offsetLeft - 8)
        element.scrollTo({ left: target, behavior: prefersReducedMotion() ? 'auto' : 'smooth' })
      }
    }
    place()
    const observer = new ResizeObserver(place)
    observer.observe(element)
    element.querySelectorAll('.st-admin__link').forEach((link) => observer.observe(link))
    void document.fonts?.ready.then(place)
    return () => {
      observer.disconnect()
      cancelAnimationFrame(frame)
    }
  }, [screen, lang, visible.length])

  return (
    <div className="container-xxl st-admin">
      <div className="st-admin__layout">
        <aside className="st-admin__aside">
          <nav className="st-admin__nav" ref={nav} aria-label={t('Administration navigation')}>
            {visible.map((section) => {
              const current = !!section.screens?.includes(screen)
              return (
                <a key={section.key} className="st-admin__link" href={section.href} aria-current={current ? 'page' : undefined}
                   onClick={section.screens ? (e) => followLink(e, section.href) : undefined}>
                  {section.icon}<span>{t(section.label)}</span>
                  {section.key === 'support' && supportOpen > 0 && (
                    <span className="st-count">{supportOpen}<span className="visually-hidden"> {t('requests awaiting a reply')}</span></span>
                  )}
                </a>
              )
            })}
            {access?.hasUserSpace && (
              <a className="st-admin__link" href={appRoutes.dashboard} onClick={(e) => followLink(e, appRoutes.dashboard)}>
                {svg(<path d="M3 12h17m-5-5 5 5-5 5M11 4H5a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h6" />)}<span>{t('Switch to user space')}</span>
              </a>
            )}
          </nav>
          <div className="st-admin__ai">
            <AdminAiReport key={lang} />
          </div>
        </aside>
        <div className="st-admin__content">{children}</div>
      </div>
    </div>
  )
}
