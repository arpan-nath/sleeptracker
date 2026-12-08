import AdminNotice from './AdminNotice'
// Liste administrative : mêmes filtres, actions et classes que Views/AdminArticles/Index.cshtml.
import { useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { getAdminArticles, publishAdminArticle, type ArticlePage } from '../api/adminArticles'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink, navigate, useLocation } from '../router'
import { statusLabel, useWriterStyles } from '../writer/common'
import { clearAdminCache, deleteAdminCache, readAdminCache, writeAdminCache } from './adminCache'
import { DelayedLoading } from './adminLoading'
import { count, shortDateTime } from './format'

const notices = { saved: 'Article saved as a draft.', updated: 'Article updated.', published: 'Article published.', unpublished: 'Article unpublished.', deleted: 'Article deleted.', rejected: 'Article rejected.' } as const
export default function AdminArticles() {
  useWriterStyles()
  const { t, lang } = useI18n()
  const { search } = useLocation()
  const params = new URLSearchParams(search)
  const [term, setTerm] = useState(params.get('search') ?? '')
  const [lastSearch, setLastSearch] = useState(params.get('search') ?? '')
  const activeSearch = params.get('search') ?? ''
  if (lastSearch !== activeSearch) { setLastSearch(activeSearch); setTerm(activeSearch) }
  const cacheKey = `articles:${lang}:${search}`
  const [data, setData] = useState<ArticlePage | null>(() => readAdminCache<ArticlePage>(cacheKey))
  const [error, setError] = useState('')
  const [forbidden, setForbidden] = useState(false)
  const [loading, setLoading] = useState(() => !readAdminCache<ArticlePage>(cacheKey))
  const [busy, setBusy] = useState(false)
  const [reload, setReload] = useState(0)
  const noticeKey = params.get('notice') ?? ''
  const notice = Object.hasOwn(notices, noticeKey) ? notices[noticeKey as keyof typeof notices] : null
  const returnTo = appRoutes.adminArticles + search
  const link = (url: string) => url + '?returnTo=' + encodeURIComponent(returnTo)
  useEffect(() => {
    let active = true
    getAdminArticles(search).then(page => {
      writeAdminCache(cacheKey, page)
      if (active) { setData(page); setError(''); setForbidden(false); setLoading(false) }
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
    const next = new URLSearchParams(search)
    next.delete('notice'); next.delete('page')
    if (value) next.set(key, value); else next.delete(key)
    setLoading(true)
    navigate(appRoutes.adminArticles + (next.size ? '?' + next.toString() : ''))
  }
  const pageUrl = (page: number) => { const next = new URLSearchParams(search); next.set('page', String(page)); next.delete('notice'); return appRoutes.adminArticles + '?' + next }
  const publish = async (id: number, enabled: boolean) => {
    setBusy(true); setError('')
    try {
      await publishAdminArticle(id, enabled)
      const next = new URLSearchParams(search); next.set('notice', enabled ? 'published' : 'unpublished')
      navigate(appRoutes.adminArticles + '?' + next); setReload(n => n + 1)
    } catch (e) { setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.')) }
    finally { setBusy(false) }
  }
  const filtered = !!(params.get('search') || params.get('state') || params.get('typeId'))
  return <div className="st-article-admin">
    <header className="st-admin__head d-flex flex-wrap justify-content-between align-items-end gap-3"><div><h1 className="st-admin__title">{t('Manage articles')}</h1><p className="st-admin__intro">{t('Write drafts and choose which articles appear publicly.')}</p></div>
      {!forbidden && <a className="btn btn-st" href={link(appRoutes.newAdminArticle)} onClick={e => followLink(e, link(appRoutes.newAdminArticle))}>{t('New article')}</a>}</header>
    {forbidden ? <section className="st-admin__card st-admin__section" role="alert">
      <p className="mb-3">{t('You do not have access to this administration section.')}</p>
      <a className="btn btn-st-ghost" href={appRoutes.admin} onClick={e => followLink(e, appRoutes.admin)}>{t('Back to overview')}</a>
    </section> : <>
    <AdminNotice text={notice ? t(notice) : ''} occurrence={`${search}:${reload}`} tone={noticeKey === 'deleted' || noticeKey === 'rejected' ? 'danger' : noticeKey === 'unpublished' ? 'warning' : 'success'} />
    {error && <div className="st-article-admin__notice" role="alert"><p>{error}</p><button className="btn btn-st-ghost" onClick={() => { setLoading(true); setReload(n => n + 1) }}>{t('Try again')}</button></div>}
    <DelayedLoading active={loading && !data} />
    <section className="st-admin__card" aria-label={t('Manage articles')} aria-busy={loading}>
      <form className="st-admin__toolbar" role="search" onSubmit={e => { e.preventDefault(); filter('search', term.trim()) }}>
        <div className="st-admin__search"><label className="visually-hidden" htmlFor="catalog-search">{t('Search by title or slug')}</label>
          <input id="catalog-search" className="form-control" type="search" maxLength={200} value={term} onChange={e => setTerm(e.target.value)} placeholder={t('Search by title or slug')} /><button className="btn btn-st" type="submit">{t('Search')}</button></div>
        <div className="row g-3 w-100"><div className="col-12 col-sm-6"><label className="form-label" htmlFor="catalog-state">{t('Status')}</label><select className="form-select" id="catalog-state" value={params.get('state') ?? ''} onChange={e => filter('state', e.target.value)}>
          <option value="">{t('All statuses')}</option>{['Draft', 'Submitted', 'Published', 'Rejected', 'Scheduled'].map(s => <option key={s} value={s}>{t((s === 'Rejected' ? 'Rejected article status' : s) as MessageKey)}</option>)}</select></div>
          <div className="col-12 col-sm-6"><label className="form-label" htmlFor="catalog-type">{t('Type')}</label><select className="form-select" id="catalog-type" value={params.get('typeId') ?? ''} onChange={e => filter('typeId', e.target.value)}><option value="">{t('All types')}</option>{data?.types.map(type => <option value={type.id} key={type.id}>{type.name}</option>)}</select></div></div>
        {filtered && <a className="btn btn-st-ghost" href={appRoutes.adminArticles} onClick={e => { setTerm(''); followLink(e, appRoutes.adminArticles) }}>{t('Clear filters')}</a>}
        {data && <p className="st-admin__count">{t('{0} results', count(lang, data.total))}</p>}
      </form>
      {data && (data.items.length === 0 ? <div className="p-3"><h2 className="st-article-admin__heading">{t(filtered ? 'No results match these filters.' : 'No articles yet')}</h2>{!filtered && <p>{t('Create your first draft. It will stay private until you publish it.')}</p>}</div> : <table className="st-admin__table" role="table"><thead role="rowgroup"><tr role="row">
        <th scope="col">{t('Title')}</th><th scope="col">{t('Status')}</th><th scope="col">{t('Publication date (UTC)')}</th><th scope="col"><span className="visually-hidden">{t('Actions')}</span></th></tr></thead><tbody role="rowgroup">
        {data.items.map(article => {
          const published = article.status === 2 && article.publishedAt !== null && Date.parse(/[Zz]|[+-]\d\d:\d\d$/.test(article.publishedAt) ? article.publishedAt : article.publishedAt + 'Z') <= Date.parse(data.utcNow)
          const label = article.status === 2 && !published ? 'Scheduled' : statusLabel(article.status)
          const edit = link(appRoutes.adminArticle(article.id, article.requiresReview ? 'review' : 'edit'))
          const comments = link(appRoutes.adminArticle(article.id, 'comments'))
          const remove = link(appRoutes.adminArticle(article.id, 'delete'))
          const likesText = article.likeCount === 1 ? t('{0} like', article.likeCount) : t('{0} likes', article.likeCount)
          const commentsText = article.commentCount === 1 ? t('{0} comment', article.commentCount) : t('{0} comments', article.commentCount)
          return <tr key={article.id} role="row"><td role="cell"><span className="st-admin__name">{article.title}</span><span className="st-admin__sub">{article.slug} · {likesText} · {commentsText}</span></td><td role="cell"><span className={`st-chip ${published ? 'st-chip--ok' : article.status === 3 ? 'st-chip--danger' : article.requiresReview || label === 'Scheduled' ? 'st-chip--pending' : ''}`}><span className="st-chip__dot" aria-hidden="true" />{t(label)}</span></td>
            <td role="cell">{article.publishedAt && <><span className="st-admin__mlabel">{t('Publication date (UTC)')}: </span><time dateTime={article.publishedAt}>{shortDateTime(lang, article.publishedAt)}</time></>}</td>
            <td role="cell" className="st-admin__cell-actions"><div className="st-admin__row-actions">
              <a className="btn btn-st-ghost" href={edit} onClick={e => followLink(e, edit)} aria-label={t(article.requiresReview ? 'Review {0}' : 'Edit {0}', article.title)}>{t(article.requiresReview ? 'Review article' : 'Edit')}</a>
              <a className="btn btn-st-ghost" href={comments} onClick={e => followLink(e, comments)} aria-label={t('Moderate comments for {0}', article.title)}>{t('Comments ({0})', article.commentCount)}</a>
              {(!article.requiresReview || published) && <button className="btn btn-st-ghost" disabled={busy} onClick={() => { void publish(article.id, !published) }} aria-label={t(published ? 'Unpublish {0}' : 'Publish {0}', article.title)}>{t(published ? 'Unpublish' : 'Publish')}</button>}
              <a className="btn btn-st-ghost" href={remove} onClick={e => followLink(e, remove)} aria-label={t('Delete {0}', article.title)}>{t('Delete')}</a>
            </div></td></tr>
        })}</tbody></table>)}
      {data && <nav className="st-admin__pager" aria-label={t('Pagination')}><span className="st-admin__count">{t('Page {0} of {1}', data.page, data.pageCount)}</span><div className="st-admin__pager-links">{data.page > 1 && <a className="btn btn-st-ghost" href={pageUrl(data.page - 1)} onClick={e => followLink(e, pageUrl(data.page - 1))}>{t('Previous page')}</a>}{data.page < data.pageCount && <a className="btn btn-st-ghost" href={pageUrl(data.page + 1)} onClick={e => followLink(e, pageUrl(data.page + 1))}>{t('Next page')}</a>}</div></nav>}
    </section>
    </>}
  </div>
}
