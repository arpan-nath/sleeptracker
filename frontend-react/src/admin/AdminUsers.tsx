import { useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { getAdminUsers, type UserPage } from '../api/adminUsers'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink, navigate, useLocation } from '../router'
import { clearAdminCache, deleteAdminCache, readAdminCache, writeAdminCache } from './adminCache'
import { DelayedLoading } from './adminLoading'
import { count } from './format'

export default function AdminUsers() {
  const { t, lang } = useI18n()
  const { search } = useLocation()
  const params = new URLSearchParams(search)
  const applied = params.get('search') ?? ''
  const [term, setTerm] = useState(applied)
  const [previous, setPrevious] = useState(applied)
  if (previous !== applied) { setPrevious(applied); setTerm(applied) }
  const cacheKey = `users:${lang}:${search}`
  const [data, setData] = useState<UserPage | null>(() => readAdminCache<UserPage>(cacheKey))
  const [loadedKey, setLoadedKey] = useState<string>(() => (readAdminCache<UserPage>(cacheKey) ? cacheKey : ''))
  const [error, setError] = useState('')
  const [forbidden, setForbidden] = useState(false)
  const [reload, setReload] = useState(0)
  useEffect(() => {
    let active = true
    getAdminUsers(search).then(result => {
      writeAdminCache(cacheKey, result)
      if (active) { setData(result); setLoadedKey(cacheKey); setError(''); setForbidden(false) }
    }).catch((e: unknown) => {
      if (e instanceof ApiError && e.status === 403) clearAdminCache()
      else deleteAdminCache(cacheKey)
      if (!active) return
      setData(null); setLoadedKey(cacheKey)
      if (e instanceof ApiError && e.status === 403) { setForbidden(true); setError('') }
      else setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'))
    })
    return () => { active = false }
  }, [search, lang, t, reload, cacheKey])
  const busy = loadedKey !== cacheKey && !error && !forbidden
  const url = (key: string, value: string) => {
    const next = new URLSearchParams(search)
    if (key !== 'page') next.delete('page')
    if (value) next.set(key, value); else next.delete(key)
    return appRoutes.adminUsers + (next.size ? '?' + next : '')
  }
  const filter = (key: string, value: string) => { const next = url(key, value); if (next === appRoutes.adminUsers + search) setReload(n => n + 1); else navigate(next) }
  const detailsUrl = (id: string) => appRoutes.adminUser(id) + '?returnTo=' + encodeURIComponent(appRoutes.adminUsers + search)
  const filtered = !!(applied || params.get('roleFilter') || params.get('status'))
  return <div className="st-user-admin">
    <header className="st-admin__head d-flex flex-wrap justify-content-between align-items-end gap-3">
      <div>
        <h1 className="st-admin__title">{t('Manage users')}</h1>
        <p className="st-admin__intro">{t('Find accounts and manage their access. Every change is recorded.')}</p>
      </div>
      {data?.canCreate && !forbidden && <a className="btn btn-st" href={appRoutes.newAdminUser} onClick={e => followLink(e, appRoutes.newAdminUser)}>{t('Create account')}</a>}
    </header>
    {forbidden ? <section className="st-admin__card st-admin__section" role="alert">
      <p className="mb-3">{t('You do not have access to this administration section.')}</p>
      <a className="btn btn-st-ghost" href={appRoutes.admin} onClick={e => followLink(e, appRoutes.admin)}>{t('Back to overview')}</a>
    </section> : <>
    {error && <div className="st-admin__card st-admin__section mb-3" role="alert"><p>{error}</p><button className="btn btn-st-ghost" onClick={() => setReload(n => n + 1)}>{t('Try again')}</button></div>}
    <DelayedLoading active={!data && !error} />
    <section className="st-admin__card" aria-label={t('Manage users')} aria-busy={busy}>
      <form className="st-admin__toolbar" role="search" onSubmit={e => { e.preventDefault(); filter('search', term.trim()) }}>
        <label className="visually-hidden" htmlFor="user-search">{t('Search by email')}</label><div className="st-admin__search"><input className="form-control" id="user-search" type="search" maxLength={256} value={term} onChange={e => setTerm(e.target.value)} placeholder={t('Email')} /><button className="btn btn-st">{t('Search')}</button>{filtered && <a className="btn btn-st-ghost" href={appRoutes.adminUsers} onClick={e => { setTerm(''); followLink(e, appRoutes.adminUsers) }}>{t('Clear search')}</a>}</div>
        <div className="row g-3 w-100"><div className="col-12 col-md-6"><label className="form-label" htmlFor="user-role">{t('Roles')}</label><select className="form-select" id="user-role" value={params.get('roleFilter') ?? ''} onChange={e => filter('roleFilter', e.target.value)}><option value="">{t('All roles')}</option>{data?.roles.map(r => <option key={r} value={r}>{t(r as MessageKey)}</option>)}</select></div>
          <div className="col-12 col-md-6"><label className="form-label" htmlFor="user-status">{t('Status')}</label><select className="form-select" id="user-status" value={params.get('status') ?? ''} onChange={e => filter('status', e.target.value)}><option value="">{t('All statuses')}</option>{data?.statuses.map(s => <option key={s} value={s}>{t(s as MessageKey)}</option>)}</select></div></div>
        {data && <p className="st-admin__count" role="status">{t('{0} accounts found', count(lang, data.total))}</p>}
      </form>
      {data && (data.users.length === 0 ? <p className="st-admin__section mb-0">{t('No accounts match these filters. Try another search.')}</p> : <table className="st-admin__table" role="table"><thead role="rowgroup"><tr role="row"><th scope="col">{t('Email')}</th><th scope="col">{t('Status')}</th><th scope="col">{t('Roles')}</th><th scope="col"><span className="visually-hidden">{t('Actions')}</span></th></tr></thead><tbody role="rowgroup">{data.users.map(u => <tr key={u.id} role="row"><td role="cell"><span className="st-admin__name">{u.email}</span></td><td role="cell"><span className={`st-chip ${u.status === 0 ? 'st-chip--ok' : 'st-chip--danger'}`}><span className="st-chip__dot" aria-hidden="true" />{t(data.statuses[u.status] as MessageKey)}</span></td><td role="cell">{u.roles.length ? u.roles.map(r => <span className="st-chip st-chip--outline" key={r}>{t(r as MessageKey)}</span>) : t('No roles')}</td><td role="cell" className="st-admin__cell-actions"><a className="btn btn-st-ghost" href={detailsUrl(u.id)} onClick={e => followLink(e, detailsUrl(u.id))} aria-label={t('Manage {0}', u.email)}>{t('Manage')}</a></td></tr>)}</tbody></table>)}
      {data && <nav className="st-admin__pager" aria-label={t('Pagination')}><span className="st-admin__count">{t('Page {0} of {1}', data.page, data.pageCount)}</span><div className="st-admin__pager-links">{data.page > 1 && <a className="btn btn-st-ghost" href={url('page', String(data.page - 1))} onClick={e => followLink(e, url('page', String(data.page - 1)))}>{t('Previous page')}</a>}{data.page < data.pageCount && <a className="btn btn-st-ghost" href={url('page', String(data.page + 1))} onClick={e => followLink(e, url('page', String(data.page + 1)))}>{t('Next page')}</a>}</div></nav>}
    </section>
    </>}
  </div>
}
