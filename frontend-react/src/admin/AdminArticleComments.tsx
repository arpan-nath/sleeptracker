// Modération des commentaires d’un article dans le portail admin React (/app/admin/articles/{id}/comments).
import { useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { deleteAdminArticleComment, getAdminArticleComments, type AdminArticleComments as CommentsData } from '../api/adminArticles'
import { useI18n } from '../i18n/context'
import { adminArticleIdOf, adminArticleReturn, appRoutes, followLink, useLocation } from '../router'
import { useWriterStyles } from '../writer/common'
import { clearAdminCache } from './adminCache'
import { DelayedLoading } from './adminLoading'
import AdminNotice from './AdminNotice'
import { shortDateTime } from './format'

export default function AdminArticleComments() {
  useWriterStyles()
  const { t, lang } = useI18n()
  const { pathname, search } = useLocation()
  const id = adminArticleIdOf(pathname) ?? 0
  const back = adminArticleReturn(search)
  const [data, setData] = useState<CommentsData | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [forbidden, setForbidden] = useState(false)
  const [notice, setNotice] = useState<{ text: string; key: number } | null>(null)
  const [deletingId, setDeletingId] = useState<number | null>(null)

  useEffect(() => {
    let active = true
    getAdminArticleComments(id)
      .then((result) => {
        if (!active) return
        setData(result)
        setError('')
        setForbidden(false)
        setLoading(false)
      })
      .catch((e: unknown) => {
        if (!active) return
        setData(null)
        setLoading(false)
        if (e instanceof ApiError && e.status === 403) {
          clearAdminCache()
          setForbidden(true)
          setError('')
        } else {
          setError(e instanceof ApiError ? e.message : t('The server could not be reached. Check your connection, then try again.'))
        }
      })
    return () => { active = false }
  }, [id, t])

  const onDelete = async (commentId: number) => {
    if (!data || deletingId !== null) return
    setDeletingId(commentId)
    setError('')
    try {
      await deleteAdminArticleComment(data.articleId, commentId)
      clearAdminCache()
      setData((current) => current
        ? { ...current, comments: current.comments.filter((c) => c.id !== commentId) }
        : current)
      setNotice((prev) => ({ text: t('Comment deleted.'), key: (prev?.key ?? 0) + 1 }))
    } catch (e: unknown) {
      setError(e instanceof ApiError ? e.message : t('Could not delete this comment. Please try again.'))
    } finally {
      setDeletingId(null)
    }
  }

  const commentCount = data?.comments.length ?? 0

  return (
    <div className="st-article-admin">
      <header className="st-admin__head">
        <div>
          <h1 className="st-admin__title">{t('Moderate comments')}</h1>
          <p className="st-admin__intro">{t('Review and remove inappropriate reader comments.')}</p>
        </div>
      </header>

      {forbidden ? (
        <section className="st-admin__card st-admin__section" role="alert">
          <p className="mb-3">{t('You do not have access to this administration section.')}</p>
          <a className="btn btn-st-ghost" href={appRoutes.admin} onClick={(e) => followLink(e, appRoutes.admin)}>
            {t('Back to overview')}
          </a>
        </section>
      ) : (
        <>
          <AdminNotice text={notice?.text ?? ''} occurrence={String(notice?.key ?? 0)} tone="danger" />
          {error && <p className="st-article-admin__notice" role="alert">{error}</p>}
          <DelayedLoading active={loading} className="" />
          {data && (
            <section className="st-article-admin__panel mb-4" aria-labelledby="article-comments-heading">
              <h2 id="article-comments-heading" className="st-article-admin__heading">{data.articleTitle}</h2>
              <p className="st-article-admin__slug">{data.articleSlug}</p>
              <div className="st-admin-comments__summary">
                <span className="st-chip">
                  {data.likeCount === 1 ? t('{0} like', data.likeCount) : t('{0} likes', data.likeCount)}
                </span>
                <span className="st-chip">
                  {commentCount === 1 ? t('{0} comment', commentCount) : t('{0} comments', commentCount)}
                </span>
              </div>

              {commentCount === 0 ? (
                <p className="mb-0 text-body-secondary">{t('No comments on this article.')}</p>
              ) : (
                <ol className="st-admin-comments__list list-unstyled">
                  {data.comments.map((comment) => (
                    <li key={comment.id} className="st-admin-comments__item">
                      <div className="st-admin-comments__head">
                        <div className="st-admin-comments__meta">
                          <span className="st-admin-comments__author">{comment.authorName}</span>
                          <span className="st-admin-comments__sub">
                            {comment.authorEmail} · <time dateTime={comment.createdAt}>{shortDateTime(lang, comment.createdAt)}</time> (UTC)
                          </span>
                        </div>
                        <button
                          type="button"
                          className="btn btn-st-ghost"
                          aria-label={t('Delete comment')}
                          disabled={deletingId === comment.id}
                          onClick={() => void onDelete(comment.id)}
                        >
                          {deletingId === comment.id ? t('Deleting…') : t('Delete')}
                        </button>
                      </div>
                      <p className="st-admin-comments__body">{comment.content}</p>
                    </li>
                  ))}
                </ol>
              )}
            </section>
          )}
          <a className="btn btn-st-ghost" href={back} onClick={(e) => followLink(e, back)}>
            {t('Manage articles')}
          </a>
        </>
      )}
    </div>
  )
}
