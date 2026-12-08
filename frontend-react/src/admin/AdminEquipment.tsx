import AdminNotice from './AdminNotice'
import { useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { getAdminEquipment, type EquipmentPage } from '../api/adminEquipment'
import { useI18n } from '../i18n/context'
import { appRoutes, followLink, navigate, useLocation } from '../router'
import { usePageStyles } from '../usePageStyles'
import css from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin-equipment.css?inline'
import { clearAdminCache, deleteAdminCache, readAdminCache, writeAdminCache } from './adminCache'
import { DelayedLoading } from './adminLoading'
import { count } from './format'

const notices = { created: 'Product created.', updated: 'Product updated.', deleted: 'Product deleted.' } as const
export default function AdminEquipment() {
  usePageStyles(css)
  const { t, lang } = useI18n()
  const { search } = useLocation()
  const params = new URLSearchParams(search)
  const applied = params.get('search') ?? ''
  const [term, setTerm] = useState(applied)
  const [lastTerm, setLastTerm] = useState(applied)
  if (lastTerm !== applied) { setLastTerm(applied); setTerm(applied) }
  const cacheKey = `equipment:${lang}:${search}`
  const [data, setData] = useState<EquipmentPage | null>(() => readAdminCache<EquipmentPage>(cacheKey))
  const [error, setError] = useState('')
  const [forbidden, setForbidden] = useState(false)
  const [loading, setLoading] = useState(() => !readAdminCache<EquipmentPage>(cacheKey))
  const [reload, setReload] = useState(0)
  const noticeKey = params.get('notice') ?? ''
  const notice = Object.hasOwn(notices, noticeKey) ? notices[noticeKey as keyof typeof notices] : null
  const filtered = !!(applied || params.get('categoryId'))
  const link = (url: string) => url + '?returnTo=' + encodeURIComponent(appRoutes.adminEquipment + search)
  useEffect(() => {
    let active = true
    getAdminEquipment(search, lang).then(result => {
      writeAdminCache(cacheKey, result)
      if (active) { setData(result); setError(''); setForbidden(false); setLoading(false) }
    })
      .catch((e: unknown) => {
        if (e instanceof ApiError && e.status === 403) clearAdminCache()
        else deleteAdminCache(cacheKey)
        if (!active) return
        setData(null); setLoading(false)
        if (e instanceof ApiError && e.status === 403) { setForbidden(true); setError('') }
        else setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'))
      })
    return () => { active = false }
  }, [search, lang, t, reload, cacheKey])
  const filter = (key: string, value: string) => {
    const next = new URLSearchParams(search); next.delete('notice'); next.delete('page')
    if (value) next.set(key, value); else next.delete(key)
    const nextSearch = next.size ? '?' + next.toString() : ''
    setLoading(true)
    if (nextSearch === search) setReload(n => n + 1)
    else navigate(appRoutes.adminEquipment + nextSearch)
  }
  const pageUrl = (page: number) => { const next = new URLSearchParams(search); next.set('page', String(page)); next.delete('notice'); return appRoutes.adminEquipment + '?' + next }
  return <div className="st-equipment-admin">
    <header className="st-admin__head d-flex flex-wrap justify-content-between align-items-end gap-3"><div><h1 className="st-admin__title">{t('Manage equipment')}</h1><p className="st-admin__intro">{t('Manage the products shown on the equipment page.')}</p></div>
      {!forbidden && <a className="btn btn-st" href={link(appRoutes.newAdminProduct)} onClick={e => followLink(e, link(appRoutes.newAdminProduct))}>{t('New product')}</a>}</header>
    {forbidden ? <section className="st-admin__card st-admin__section" role="alert">
      <p className="mb-3">{t('You do not have access to this administration section.')}</p>
      <a className="btn btn-st-ghost" href={appRoutes.admin} onClick={e => followLink(e, appRoutes.admin)}>{t('Back to overview')}</a>
    </section> : <>
    <AdminNotice text={notice ? t(notice) : ''} occurrence={search} tone={noticeKey === 'deleted' ? 'danger' : 'success'} />
    {error && <div className="st-equipment-admin__notice" role="alert"><p>{error}</p><button className="btn btn-st-ghost" onClick={() => { setLoading(true); setReload(n => n + 1) }}>{t('Try again')}</button></div>}
    <DelayedLoading active={loading && !data} />
    <section className="st-admin__card" aria-label={t('Manage equipment')} aria-busy={loading}>
      <form className="st-admin__toolbar" role="search" onSubmit={e => { e.preventDefault(); filter('search', term.trim()) }}>
        <div className="st-admin__search"><label className="visually-hidden" htmlFor="catalog-search">{t('Search by product name')}</label><input className="form-control" id="catalog-search" type="search" maxLength={200} value={term} onChange={e => setTerm(e.target.value)} placeholder={t('Search by product name')} /><button className="btn btn-st" type="submit">{t('Search')}</button></div>
        <div className="row g-3 w-100"><div className="col-12 col-sm-6"><label className="form-label" htmlFor="catalog-category">{t('Category')}</label><select className="form-select" id="catalog-category" value={params.get('categoryId') ?? ''} onChange={e => filter('categoryId', e.target.value)}><option value="">{t('All categories')}</option>{data?.categories.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></div></div>
        {filtered && <a className="btn btn-st-ghost" href={appRoutes.adminEquipment} onClick={e => { setTerm(''); followLink(e, appRoutes.adminEquipment) }}>{t('Clear filters')}</a>}
        {data && <p className="st-admin__count">{t('{0} results', count(lang, data.total))}</p>}
      </form>
      {data && (data.items.length === 0 ? <div className="p-3"><h2 className="st-equipment-admin__heading">{t(filtered ? 'No results match these filters.' : 'No products yet')}</h2>{!filtered && <p>{t('Create a product to add it to the public equipment page.')}</p>}</div> : <>
        <div className="st-admin__toolbar"><p className="st-admin__hint" id="clicks-help">{t('Clicks count visits to merchant links through SleepTrack, not unique visitors or purchases.')}</p></div>
        <table className="st-admin__table" role="table" aria-describedby="clicks-help"><thead role="rowgroup"><tr role="row"><th scope="col">{t('Product')}</th><th scope="col">{t('Category')}</th><th scope="col" className="st-admin__num">{t('Display order')}</th><th scope="col" className="st-admin__num">{t('Total clicks')}</th><th scope="col"><span className="visually-hidden">{t('Actions')}</span></th></tr></thead><tbody role="rowgroup">
          {data.items.map(p => <tr key={p.id} role="row"><td role="cell"><span className="st-admin__name" lang={p.displayLanguage}>{p.displayName}</span></td><td role="cell"><span className="visually-hidden">{t('Category')}: </span>{p.categoryName}</td><td role="cell" className="st-admin__num"><span className="st-admin__mlabel">{t('Display order')}: </span>{count(lang, p.displayOrder)}</td><td role="cell" className="st-admin__num"><span className="st-admin__mlabel">{t('Total clicks')}: </span>{count(lang, p.affiliateClickCount)}</td>
            <td role="cell" className="st-admin__cell-actions"><div className="st-admin__row-actions">{(['edit', 'delete'] as const).map(action => <a key={action} className="btn btn-st-ghost" href={link(appRoutes.adminProduct(p.id, action))} onClick={e => followLink(e, link(appRoutes.adminProduct(p.id, action)))} aria-label={t(action === 'edit' ? 'Edit {0}' : 'Delete {0}', p.displayName)}>{t(action === 'edit' ? 'Edit' : 'Delete')}</a>)}</div></td></tr>)}
        </tbody></table></>)}
      {data && <nav className="st-admin__pager" aria-label={t('Pagination')}><span className="st-admin__count">{t('Page {0} of {1}', data.page, data.pageCount)}</span><div className="st-admin__pager-links">{data.page > 1 && <a className="btn btn-st-ghost" href={pageUrl(data.page - 1)} onClick={e => followLink(e, pageUrl(data.page - 1))}>{t('Previous page')}</a>}{data.page < data.pageCount && <a className="btn btn-st-ghost" href={pageUrl(data.page + 1)} onClick={e => followLink(e, pageUrl(data.page + 1))}>{t('Next page')}</a>}</div></nav>}
    </section>
    </>}
  </div>
}
