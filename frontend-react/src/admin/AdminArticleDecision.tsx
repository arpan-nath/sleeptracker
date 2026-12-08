// Examen et confirmation de suppression : mêmes parcours que les vues Razor, sans HTML interprété.
import { useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { deleteAdminArticle, getAdminArticle, reviewAdminArticle } from '../api/adminArticles'
import { CharacterCount } from '../forms/CharacterCount'
import { counterId } from '../forms/formUtils'
import { useI18n } from '../i18n/context'
import { adminArticleIdOf, adminArticleReturn, appRoutes, followLink, navigate, useLocation } from '../router'
import { statusLabel, useWriterStyles } from '../writer/common'
import { DelayedLoading } from './adminLoading'

export default function AdminArticleDecision({ remove = false }: { remove?: boolean }) {
  useWriterStyles()
  const { t } = useI18n()
  const { pathname, search } = useLocation()
  const id = adminArticleIdOf(pathname) ?? 0
  const back = adminArticleReturn(search)
  const [data, setData] = useState<Awaited<ReturnType<typeof getAdminArticle>> | null>(null)
  const [error, setError] = useState('')
  const [reason, setReason] = useState('')
  const [reasonError, setReasonError] = useState('')
  const [busy, setBusy] = useState(false)
  useEffect(() => {
    let active = true
    getAdminArticle(id).then(article => { if (active) { if (!remove && !article.article.requiresReview) { navigate(appRoutes.adminArticle(id, 'edit') + '?returnTo=' + encodeURIComponent(back), { replace: true }); return } setData(article) } }).catch((e: unknown) => { if (active) setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.')) })
    return () => { active = false }
  }, [id, t, remove, back])
  const act = async (accepted: boolean) => {
    if (!data || busy) return
    if (!remove && !accepted && !reason.trim()) { setReasonError(t('Give a rejection reason of 1 to 2000 characters.')); return }
    setBusy(true); setError(''); setReasonError('')
    try {
      if (remove) await deleteAdminArticle(id)
      else await reviewAdminArticle(id, accepted, reason, data.article.submissionToken)
      const url = new URL(back, window.location.origin)
      url.searchParams.set('notice', remove ? 'deleted' : accepted ? 'published' : 'rejected')
      navigate(url.pathname + url.search)
    } catch (e) {
      setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'))
      if (e instanceof ApiError) setReasonError(e.fieldErrors.reason?.join(' ') ?? '')
    } finally { setBusy(false) }
  }
  const a = data?.article
  return <div className="st-article-admin"><header className="st-admin__head"><h1 className="st-admin__title">{remove ? t('Delete article') : a?.title ?? t('Review article')}</h1>{!remove && <p className="st-admin__intro">{t('Review the submitted article before publishing or giving a rejection reason.')}</p>}</header>
    {error && <p className="st-article-admin__notice" role="alert">{error}</p>}
    <DelayedLoading active={!a && !error} className="" />
    {a && (remove ? <section className="st-article-admin__panel" aria-labelledby="article-title"><h2 id="article-title" className="st-article-admin__heading">{a.title}</h2><p className="st-article-admin__slug">{a.slug}</p><p>{t('This permanently deletes the article, its comments and likes. Shared tags are kept. This cannot be undone.')}</p>
      <button className="btn btn-st" disabled={busy} onClick={() => { void act(false) }}>{t('Confirm deletion')}</button></section> : <>
      <div className="st-article-admin__panel"><p><strong>{t(statusLabel(a.status))}</strong></p>
        {a.rejectionReason && <><h2 className="st-article-admin__heading">{t('Rejection reason')}</h2><p className="st-article-admin__text">{a.rejectionReason}</p></>}
        <h2 className="st-article-admin__heading">{t('Article summary')}</h2><p className="st-article-admin__text">{a.summary}</p>
        <h2 className="st-article-admin__heading">{t('Article body')}</h2><div className="st-article-admin__text">{a.body}</div>
        <dl className="mt-4"><dt>{t('Slug (optional)')}</dt><dd className="st-article-admin__text">{a.slug}</dd><dt>{t('Tags (optional)')}</dt><dd className="st-article-admin__text">{a.tags.join(', ')}</dd>{a.coverImageUrl && <><dt>{t('Cover image URL (optional)')}</dt><dd className="st-article-admin__text">{a.coverImageUrl}</dd></>}</dl>
      </div>
      {data.canReview ? <section className="st-article-admin__panel mt-4" aria-labelledby="decision-title"><h2 className="st-article-admin__heading" id="decision-title">{t('Review article')}</h2>
        <button className="btn btn-st mb-4" disabled={busy} onClick={() => { void act(true) }}>{t('Approve and publish')}</button>
        <form noValidate onSubmit={e => { e.preventDefault(); void act(false) }}><label className="form-label" htmlFor="reason">{t('Rejection reason')}</label><textarea id="reason" className="form-control" rows={4} maxLength={2000} value={reason} onChange={e => setReason(e.target.value)} aria-invalid={!!reasonError} aria-describedby={`reason-help reason-error ${counterId('reason')}`} /><p id="reason-help" className="st-article-admin__help">{t('Give a rejection reason of 1 to 2000 characters.')}</p><span id="reason-error" className="st-article-admin__error" aria-live="polite">{reasonError}</span><CharacterCount fieldId="reason" length={reason.length} max={2000} /><button className="btn btn-st-ghost mt-3" disabled={busy}>{t('Reject article')}</button></form>
      </section> : a.status === 1 && <p className="mt-4">{t('Another administrator must review your article.')}</p>}
    </>)}
    <a className="btn btn-st-ghost mt-4" href={back} onClick={e => followLink(e, back)}>{t(remove ? 'Cancel' : 'Manage articles')}</a>
  </div>
}
