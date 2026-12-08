// Même journal que Views/AdminAudit : recherche explicite, filtres immédiats, dates UTC et types d'événement.
import { useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { getAuditOptions, getAuditPage, type AuditOption, type AuditOptions, type AuditPage } from '../api/adminAudit'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink, navigate, useLocation } from '../router'
import { usePageStyles } from '../usePageStyles'
import AuditTable from './AuditTable'
import { clearAdminCache, deleteAdminCache, readAdminCache, writeAdminCache } from './adminCache'
import { DelayedLoading } from './adminLoading'
import { count } from './format'
import css from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin-audit.css?inline'

export default function AdminAudit() {
  usePageStyles(css)
  const { t, lang } = useI18n()
  const { search } = useLocation()
  const params = new URLSearchParams(search)
  const applied = params.get('search') ?? ''
  const [term, setTerm] = useState(applied)
  const [previous, setPrevious] = useState(applied)
  if (previous !== applied) { setPrevious(applied); setTerm(applied) }
  const optionsKey = `audit-options:${lang}`
  const pageKey = `audit-page:${lang}:${search}`
  const [options, setOptions] = useState<AuditOptions | null>(() => readAdminCache<AuditOptions>(optionsKey))
  const [optionError, setOptionError] = useState('')
  const [forbidden, setForbidden] = useState(false)
  const [result, setResult] = useState<{ data?: AuditPage; error?: string; forbidden?: boolean; fields?: Record<string, string[]>; query: string } | null>(() => {
    const cached = readAdminCache<AuditPage>(pageKey)
    return cached ? { data: cached, query: search } : null
  })
  const [reload, setReload] = useState(0)
  useEffect(() => {
    let active = true
    getAuditOptions(lang).then(o => {
      writeAdminCache(optionsKey, o)
      if (active) { setOptions(o); setOptionError(''); setForbidden(false) }
    }).catch((e: unknown) => {
      if (e instanceof ApiError && e.status === 403) clearAdminCache()
      else deleteAdminCache(optionsKey)
      if (!active) return
      setOptions(null)
      if (e instanceof ApiError && e.status === 403) { setForbidden(true); setOptionError('') }
      else setOptionError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'))
    })
    return () => { active = false }
  }, [lang, t, reload, optionsKey])
  useEffect(() => {
    let active = true
    getAuditPage(search, lang).then(data => {
      writeAdminCache(pageKey, data)
      if (active) setResult({ data, query: search })
    }).catch((e: unknown) => {
      if (e instanceof ApiError && e.status === 403) clearAdminCache()
      else deleteAdminCache(pageKey)
      if (!active) return
      if (e instanceof ApiError && e.status === 403) setResult({ query: search, forbidden: true })
      else setResult({ query: search, error: e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'), fields: e instanceof ApiError ? e.fieldErrors : {} })
    })
    return () => { active = false }
  }, [search, lang, t, reload, pageKey])
  const current = result?.query === search ? result : null
  const data = current?.data ?? result?.data
  const errors = current?.fields ?? {}
  const filtered = ['search', 'roleFilter', 'category', 'importance', 'action', 'from', 'to'].some(key => !!params.get(key))
  const url = (key: string, value: string) => {
    const next = new URLSearchParams(search)
    if (key !== 'page') next.delete('page')
    if (value) next.set(key, value); else next.delete(key)
    return appRoutes.adminAudit + (next.size ? '?' + next.toString() : '')
  }
  const filter = (key: string, value: string) => {
    const next = url(key, value)
    if (next === appRoutes.adminAudit + search) setReload(n => n + 1)
    else navigate(next)
  }
  const select = (key: string, label: MessageKey, empty: MessageKey, choices: AuditOption[]) => <div className="st-audit__filter-field">
    <label className="form-label" htmlFor={'audit-' + key}>{t(label)}</label>
    <select className="form-select" id={'audit-' + key} value={params.get(key) ?? ''} onChange={e => filter(key, e.target.value)}>
      <option value="">{t(empty)}</option>{choices.map(c => <option value={c.value} key={c.value}>{c.label}</option>)}
    </select>
  </div>
  const isForbidden = forbidden || !!current?.forbidden
  return <div className="st-audit">
    <header className="st-admin__head"><h1 className="st-admin__title">{t('Audit log')}</h1>
      {options && <p className="st-admin__intro">{t(options.canViewAllCategories ? 'Review user and administration activity recorded across SleepTrack.' : 'Review user account activity recorded across SleepTrack.')}</p>}
    </header>
    {isForbidden ? <section className="st-admin__card st-admin__section" role="alert">
      <p className="mb-3">{t('You do not have access to this administration section.')}</p>
      <a className="btn btn-st-ghost" href={appRoutes.admin} onClick={e => followLink(e, appRoutes.admin)}>{t('Back to overview')}</a>
    </section> : <>
    {options && <div className="st-audit__legend" role="group" aria-label={t('Audit event legend')}>
      {options.eventTypes.map(item => <span className={`st-chip st-audit__importance st-audit__importance--${item.value}`} key={item.value}>{item.label}</span>)}
      <p className="st-admin__sub mb-0">{t('Colors describe the action’s impact, not an error or a security incident.')}</p>
    </div>}
    {(optionError || current?.error) && <div className="st-admin__card st-admin__section mb-3" role="alert"><p>{optionError || current?.error}</p><button className="btn btn-st-ghost" onClick={() => setReload(n => n + 1)}>{t('Try again')}</button></div>}
    <DelayedLoading active={(!current && !data) || (!options && !optionError)} />
    <section className="st-admin__card" aria-label={t('Audit log')} aria-busy={!current}>
      <form className="st-admin__toolbar flex-column align-items-stretch" role="search" noValidate onSubmit={e => { e.preventDefault(); filter('search', term.trim()) }}>
        <label className="visually-hidden" htmlFor="audit-search">{t('Search by email')}</label>
        <div className="st-admin__search st-audit__search"><input className="form-control" id="audit-search" type="search" maxLength={256} value={term} onChange={e => setTerm(e.target.value)} placeholder={t('Search by email')} /><button className="btn btn-st">{t('Search')}</button></div>
        {options && <div className="st-audit__filter-grid st-audit__filter-grid--selects">
          {select('roleFilter', 'Current role of actor or affected account', 'All roles', options.roles.map(role => ({ value: role, label: t(role as MessageKey) })))}
          {options.canViewAllCategories && select('category', 'Category', 'All categories', options.categories)}
          {select('importance', 'Event type', 'All event types', options.eventTypes)}
          {select('action', 'Action', 'All actions', options.actions)}
        </div>}
        <div className="st-audit__filter-grid">{(['from', 'to'] as const).map(key => <div className="st-audit__filter-field" key={key}>
          <label className="form-label" htmlFor={'audit-' + key}>{t(key === 'from' ? 'From' : 'To')} ({t('UTC')})</label>
          <input className="form-control" id={'audit-' + key} type="date" lang={lang} value={params.get(key) ?? ''} onChange={e => filter(key, e.target.value)} aria-describedby={'audit-' + key + '-error'} aria-invalid={!!errors[key]} />
          <p id={'audit-' + key + '-error'} className="invalid-feedback d-block mb-0" aria-live="polite">{errors[key]?.join(' ')}</p>
        </div>)}</div>
        <div className="st-audit__filter-footer">
          {data && <p className="st-admin__count mb-0" role="status">{t('{0} events found', count(lang, data.total))}</p>}
          {filtered ? <a className="btn btn-st-ghost" href={appRoutes.adminAudit} onClick={e => { setTerm(''); followLink(e, appRoutes.adminAudit) }}>{t('Clear filters')}</a> : <button className="btn btn-st-ghost" type="button" disabled>{t('Clear filters')}</button>}
        </div>
      </form>
      {data && (data.entries.length ? <AuditTable entries={data.entries} full returnTo={appRoutes.adminAudit + search} /> : <p className="st-admin__section mb-0">{t(filtered ? 'No audit events match these filters.' : 'No audit events recorded yet.')}</p>)}
      {data && <nav className="st-admin__pager" aria-label={t('Pagination')}><span className="st-admin__count">{t('Page {0} of {1}', data.page, data.pageCount)}</span><div className="st-admin__pager-links">
        {data.page > 1 && <a className="btn btn-st-ghost" href={url('page', String(data.page - 1))} onClick={e => followLink(e, url('page', String(data.page - 1)))}>{t('Previous page')}</a>}
        {data.page < data.pageCount && <a className="btn btn-st-ghost" href={url('page', String(data.page + 1))} onClick={e => followLink(e, url('page', String(data.page + 1)))}>{t('Next page')}</a>}
      </div></nav>}
    </section>
    </>}
  </div>
}
