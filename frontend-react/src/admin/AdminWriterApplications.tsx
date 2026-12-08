// Liste administrative : mêmes filtres, ordre et pagination que Razor.
import { useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { applicationStatuses, getApplications, type ApplicationPage } from '../api/adminWriterApplications'
import { useI18n } from '../i18n/context'
import { appRoutes, followLink, navigate, useLocation } from '../router'
import { usePageStyles } from '../usePageStyles'
import { clearAdminCache, deleteAdminCache, readAdminCache, writeAdminCache } from './adminCache'
import { DelayedLoading } from './adminLoading'
import { count, shortDateTime } from './format'
import css from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/writer-applications.css?inline'

export default function AdminWriterApplications() {
  usePageStyles(css)
  const { t, lang } = useI18n()
  const { search } = useLocation()
  const params = new URLSearchParams(search)
  const applied = params.get('search') ?? ''
  const [term, setTerm] = useState(applied)
  const [previous, setPrevious] = useState(applied)
  if (previous !== applied) { setPrevious(applied); setTerm(applied) }
  const cacheKey = `writer-apps:${lang}:${search}`
  const [result, setResult] = useState<{ query: string; data?: ApplicationPage; error?: string; forbidden?: boolean } | null>(() => {
    const cached = readAdminCache<ApplicationPage>(cacheKey)
    return cached ? { query: search, data: cached } : null
  })
  const [reload, setReload] = useState(0)
  useEffect(() => {
    let active = true
    getApplications(search, lang).then(data => {
      writeAdminCache(cacheKey, data)
      if (active) setResult({ query: search, data })
    })
      .catch((e: unknown) => {
        if (e instanceof ApiError && e.status === 403) clearAdminCache()
        else deleteAdminCache(cacheKey)
        if (!active) return
        if (e instanceof ApiError && e.status === 403) setResult({ query: search, forbidden: true })
        else setResult({ query: search, error: e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.') })
      })
    return () => { active = false }
  }, [search, lang, t, reload, cacheKey])
  const current = result?.query === search ? result : null
  const data = current?.data ?? result?.data
  const filtered = !!(applied || params.get('status'))
  const url = (key: string, value: string) => {
    const next = new URLSearchParams(search)
    if (key !== 'page') next.delete('page')
    if (value) next.set(key, value); else next.delete(key)
    return appRoutes.adminWriterApplications + (next.size ? '?' + next : '')
  }
  const filter = (key: string, value: string) => {
    const next = url(key, value)
    if (next === appRoutes.adminWriterApplications + search) setReload(n => n + 1)
    else navigate(next)
  }
  const detailUrl = (id: number) => appRoutes.adminWriterApplication(id) + '?returnTo=' + encodeURIComponent(appRoutes.adminWriterApplications + search)
  return <div className="st-writer"><header className="st-admin__head"><h1 className="st-admin__title">{t('Writer applications')}</h1><p className="st-admin__intro">{t('Review motivations and private CVs. Pending applications appear first.')}</p></header>
    {current?.forbidden ? <section className="st-admin__card st-admin__section" role="alert">
      <p className="mb-3">{t('You do not have access to this administration section.')}</p>
      <a className="btn btn-st-ghost" href={appRoutes.admin} onClick={e => followLink(e, appRoutes.admin)}>{t('Back to overview')}</a>
    </section> : <>
    <DelayedLoading active={!current && !data} />
    {current?.error && <div className="st-writer__notice" role="alert"><p>{current.error}</p><button className="btn btn-st-ghost" onClick={() => setReload(n => n + 1)}>{t('Try again')}</button></div>}
    <section className="st-admin__card" aria-label={t('Writer applications')} aria-busy={!current}>
      <form className="st-admin__toolbar flex-column align-items-stretch" role="search" onSubmit={e => { e.preventDefault(); filter('search', term.trim()) }}>
        <div className="d-flex flex-wrap gap-2"><label className="visually-hidden" htmlFor="writer-search">{t('Search by email')}</label><input className="form-control w-auto flex-grow-1" id="writer-search" type="search" maxLength={256} value={term} onChange={e => setTerm(e.target.value)} placeholder={t('Search by email')} /><button className="btn btn-st">{t('Search')}</button></div>
        <div className="row g-3 align-items-end">
          <div className="col-12 col-md-6 col-lg-4"><label className="form-label" htmlFor="writer-status">{t('Status')}</label><select className="form-select" id="writer-status" value={params.get('status') ?? ''} onChange={e => filter('status', e.target.value)}><option value="">{t('All statuses')}</option>{applicationStatuses.map(s => <option value={s} key={s}>{t(s)}</option>)}</select></div>
          {filtered && <div className="col-auto"><a className="btn btn-st-ghost" href={appRoutes.adminWriterApplications} onClick={e => { setTerm(''); followLink(e, appRoutes.adminWriterApplications) }}>{t('Clear filters')}</a></div>}
        </div>
        {data && data.pageCount <= 1 && <p className="st-admin__count mb-0" role="status">{t('{0} results', count(lang, data.applications.length))}</p>}
      </form>
      {data && (data.applications.length === 0 ? <p className="st-admin__section mb-0">{t(filtered ? 'No writer applications match these filters.' : 'No writer applications yet.')}</p> : <>
        <table className="st-admin__table" role="table"><thead role="rowgroup"><tr role="row"><th scope="col">{t('Email')}</th><th scope="col">{t('Status')}</th><th scope="col">{t('Submitted on')}</th><th scope="col"><span className="visually-hidden">{t('Actions')}</span></th></tr></thead><tbody role="rowgroup">{data.applications.map(a => <tr key={a.id} role="row">
          <td role="cell"><span className="st-admin__name">{a.email}</span></td><td role="cell"><span className="visually-hidden">{t('Status')}: </span><span className={`st-chip ${a.status === 0 ? 'st-chip--pending' : a.status === 1 ? 'st-chip--ok' : 'st-chip--danger'}`}><span className="st-chip__dot" aria-hidden="true" />{t(applicationStatuses[a.status])}</span></td>
          <td role="cell"><span className="st-admin__mlabel">{t('Submitted on')}: </span><time dateTime={a.submittedAt}>{shortDateTime(lang, a.submittedAt)} {t('UTC')}</time></td>
          <td role="cell" className="st-admin__cell-actions"><a className="btn btn-st-ghost" href={detailUrl(a.id)} onClick={e => followLink(e, detailUrl(a.id))} aria-label={t('Review application from {0}', a.email)}>{t('Review application')}</a></td>
        </tr>)}</tbody></table>
        <nav className="st-admin__pager" aria-label={t('Pagination')}><span className="st-admin__count" role="status">{t('Page {0} of {1}', data.page, data.pageCount)}</span><div className="st-admin__pager-links">
          {data.page > 1 && <a className="btn btn-st-ghost" href={url('page', String(data.page - 1))} onClick={e => followLink(e, url('page', String(data.page - 1)))}>{t('Previous page')}</a>}
          {data.page < data.pageCount && <a className="btn btn-st-ghost" href={url('page', String(data.page + 1))} onClick={e => followLink(e, url('page', String(data.page + 1)))}>{t('Next page')}</a>}
        </div></nav>
      </>)}
    </section>
    </>}
  </div>
}
