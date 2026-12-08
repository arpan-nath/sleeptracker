// src/admin/AdminOverview.tsx — accueil de l'administration React (issue #86), comme Views/Admin/Index.cshtml : accès
// rapides, totaux, statistiques par période (AdminStatistics) et activité d'audit récente, selon les droits du compte.
import { useEffect, useState } from 'react'
import adminAuditCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin-audit.css?inline'
import { getAdminOverview, type AdminOverview as Overview } from '../api/admin'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { usePageStyles } from '../usePageStyles'
import AdminStatistics from './AdminStatistics'
import AuditTable from './AuditTable'
import { appRoutes, followLink } from '../router'
import { deleteAdminCache, readAdminCache, writeAdminCache } from './adminCache'
import { DelayedLoading } from './adminLoading'
import { count } from './format'

type State = { status: 'loading' } | { status: 'error' } | { status: 'ready'; overview: Overview }

// Raccourcis : pages Razor tant que leur section n'a pas d'écran React
const quickLinks = {
  suspended: appRoutes.adminUsers + '?status=Suspended',
  articles: appRoutes.adminArticles + '?state=Submitted',
  applications: appRoutes.adminWriterApplications + '?status=Pending',
  equipment: appRoutes.adminEquipment,
  audit: appRoutes.adminAudit,
}

export default function AdminOverview() {
  usePageStyles(adminAuditCss)
  const { t, lang } = useI18n()
  const cacheKey = `overview:${lang}`
  const [state, setState] = useState<State>(() => {
    const cached = readAdminCache<Overview>(cacheKey)
    return cached ? { status: 'ready', overview: cached } : { status: 'loading' }
  })
  const [reload, setReload] = useState(0)

  useEffect(() => {
    let active = true
    getAdminOverview()
      .then((overview) => {
        writeAdminCache(cacheKey, overview)
        if (active) setState({ status: 'ready', overview })
      })
      .catch(() => {
        deleteAdminCache(cacheKey)
        if (active) setState({ status: 'error' })
      })
    return () => { active = false }
  }, [reload, lang, cacheKey])

  const header = (
    <header className="st-admin__head">
      <h1 className="st-admin__title">{t('Administration')}</h1>
      <p className="st-admin__intro">{t('An overview of SleepTrack activity across all available data.')}</p>
    </header>
  )
  if (state.status === 'loading') return <>{header}<DelayedLoading active className="st-app-state" /></>
  if (state.status === 'error') {
    return (
      <>
        {header}
        <div className="st-app-state st-app-state--error" role="alert">
          <p>{t('The server could not be reached. Check your connection, then try again.')}</p>
          <button type="button" className="btn btn-st-ghost" onClick={() => { setState({ status: 'loading' }); setReload((n) => n + 1) }}>{t('Try again')}</button>
        </div>
      </>
    )
  }

  const { overview } = state
  const q = overview.queues
  const quick: Array<{ key: string; href: string; head: MessageKey; value: number | null; meta: string }> = q ? ([
    { key: 'suspended', href: quickLinks.suspended, head: 'Suspended accounts', value: q.suspendedAccounts, meta: t('Manage accounts and access') },
    { key: 'articles', href: quickLinks.articles, head: 'Articles pending review', value: q.pendingArticles, meta: t('{0} published articles', count(lang, q.publishedArticles ?? 0)) },
    { key: 'applications', href: quickLinks.applications, head: 'Pending writer applications', value: q.pendingWriterApplications, meta: t('Review writer applications') },
    { key: 'equipment', href: quickLinks.equipment, head: 'Equipment catalog', value: q.equipmentCount, meta: t('Manage listed products') },
  ] satisfies Array<{ key: string; href: string; head: MessageKey; value: number | null; meta: string }>).filter((item) => item.value != null) : []


  return (
    <>
      {header}
      {quick.length > 0 && (
        <section className="st-admin__section-block st-admin__shortcuts" aria-labelledby="admin-queues-heading">
          <div className="st-admin__section-head"><h2 id="admin-queues-heading" className="st-admin__h2">{t('Quick access')}</h2></div>
          <div className="st-admin__grid">
            {quick.map((item) => (
              <a key={item.key} className="st-admin__quick" href={item.href} onClick={['articles', 'equipment', 'suspended', 'applications'].includes(item.key) ? e => followLink(e, item.href) : undefined}>
                <span className="st-admin__quick-head">
                  <span>{t(item.head)}</span>
                  <svg className="st-admin__quick-arrow" width="16" height="16" viewBox="0 0 24 24" fill="none"
                       stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M5 12h14m-6-6 6 6-6 6" />
                  </svg>
                </span>{' '}
                <span className="st-admin__quick-count">{count(lang, item.value)}</span>{' '}
                <span className="st-admin__quick-meta">{item.meta}</span>
              </a>
            ))}
          </div>
        </section>
      )}
      <AdminStatistics hasManualTestData={overview.hasManualTestData} />
      {overview.canViewAudit && (
        <section className="st-admin__section-block" aria-labelledby="admin-recent-audit-heading">
          <div className="st-admin__section-head">
            <h2 id="admin-recent-audit-heading" className="st-admin__h2">{t('Recent audit activity')}</h2>
            <a className="btn btn-st-ghost" href={quickLinks.audit} onClick={e => followLink(e, quickLinks.audit)}>{t('View full audit log')}</a>
          </div>
          <div className="st-admin__card">
            {overview.recentAudit.length === 0
              ? <p className="st-admin__section mb-0">{t('No audit events recorded yet.')}</p>
              : <AuditTable entries={overview.recentAudit} />}
          </div>
        </section>
      )}
    </>
  )
}
