// src/writer/WriterArticleDetails.tsx — un article du rédacteur (issue #86), comme Views/WriterArticles/Details.cshtml et
// _ArticleReviewContent : état, motif du refus, contenu ; modifier et soumettre seulement un brouillon ou un refus.
import { useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { getMyArticle, submitArticle, type WriterArticle } from '../api/writerArticles'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { appRoutes, followLink, useLocation, writerArticleIdOf } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { noticeOf, notices, statusLabel, useWriterStyles } from './common'

type State = { status: 'loading' } | { status: 'error' } | { status: 'notFound' } | { status: 'ready'; article: WriterArticle }

export default function WriterArticleDetails() {
  useWriterStyles()
  const { t } = useI18n()
  const { pathname, search } = useLocation()
  const id = writerArticleIdOf(pathname) ?? 0
  const [state, setState] = useState<State>({ status: 'loading' })
  const [notice, setNotice] = useState<MessageKey | null>(() => noticeOf(search))
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    let active = true
    getMyArticle(id)
      .then((article) => { if (active) setState({ status: 'ready', article }) })
      .catch((error: unknown) => { if (active) setState({ status: error instanceof ApiError && error.status === 404 ? 'notFound' : 'error' }) })
    return () => { active = false }
  }, [id])

  const title = state.status === 'ready' ? state.article.title : t('My articles')
  useEffect(() => { document.title = `${title} - SleepTrack` }, [title])

  const submit = async () => {
    setSubmitting(true)
    try {
      setState({ status: 'ready', article: await submitArticle(id) })
      setNotice(notices.submitted)
    } catch {
      setNotice(notices.changed)
    } finally {
      setSubmitting(false)
    }
  }

  const back = (
    <a className="btn btn-st-ghost" href={appRoutes.writerArticles} onClick={(e) => followLink(e, appRoutes.writerArticles)}>{t('My articles')}</a>
  )

  if (state.status !== 'ready') {
    return (
      <div className="container-xxl st-admin st-article-admin">
        <header className="st-admin__head"><h1 className="st-admin__title">{t('My articles')}</h1></header>
        <DelayedLoading active={state.status === 'loading'} />
        {state.status === 'notFound' && <div className="st-article-admin__panel"><p>{t('This article does not exist.')}</p>{back}</div>}
        {state.status === 'error' && (
          <div className="st-app-state st-app-state--error" role="alert">
            <p>{t('Your articles could not be loaded. Check your connection, then try again.')}</p>{back}
          </div>
        )}
      </div>
    )
  }

  const { article } = state
  return (
    <div className="container-xxl st-admin st-article-admin">
      <header className="st-admin__head"><h1 className="st-admin__title">{article.title}</h1></header>
      {notice && <p className="st-article-admin__notice" role="status">{t(notice)}</p>}
      <div className="st-article-admin__panel">
        <p><strong>{t(statusLabel(article.status))}</strong></p>
        {article.rejectionReason && (
          <>
            <h2 className="st-article-admin__heading">{t('Rejection reason')}</h2>
            <p className="st-article-admin__text">{article.rejectionReason}</p>
          </>
        )}
        <h2 className="st-article-admin__heading">{t('Article summary')}</h2>
        <p className="st-article-admin__text">{article.summary}</p>
        <h2 className="st-article-admin__heading">{t('Article body')}</h2>
        <div className="st-article-admin__text">{article.body}</div>
        <dl className="mt-4">
          <dt>{t('Slug (optional)')}</dt><dd className="st-article-admin__text">{article.slug}</dd>
          <dt>{t('Tags (optional)')}</dt><dd className="st-article-admin__text">{article.tags.join(', ')}</dd>
          {article.coverImageUrl && <><dt>{t('Cover image URL (optional)')}</dt><dd className="st-article-admin__text">{article.coverImageUrl}</dd></>}
        </dl>
      </div>
      <div className="st-article-admin__actions mt-4">
        {article.editable ? (
          <>
            <a className="btn btn-st-ghost" href={appRoutes.editWriterArticle(id)} onClick={(e) => followLink(e, appRoutes.editWriterArticle(id))}>{t('Edit')}</a>
            <button className="btn btn-st" type="button" disabled={submitting} onClick={() => { void submit() }}>{t('Submit for review')}</button>
          </>
        ) : (
          <p>{t('Submitted and published articles cannot be edited by their author.')}</p>
        )}
        {back}
      </div>
    </div>
  )
}
