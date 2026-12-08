// src/writer/WriterArticles.tsx — « Mes articles » du rédacteur dans le client React (issue #86), mêmes contenus, classes et
// textes que Views/WriterArticles/Index.cshtml, à partir de GET /api/writer/articles.
import { useEffect, useState } from 'react'
import { getMyArticles, type WriterArticle } from '../api/writerArticles'
import { useI18n } from '../i18n/context'
import { appRoutes, followLink, useLocation } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { deleteScreenCache, readScreenCache, writeScreenCache } from '../shell/screenCache'
import { noticeOf, statusLabel, useWriterStyles } from './common'

type State = { status: 'loading' } | { status: 'error' } | { status: 'ready'; articles: WriterArticle[] }

export default function WriterArticles() {
  useWriterStyles()
  const { t } = useI18n()
  const { search } = useLocation()
  const notice = noticeOf(search)
  const cacheKey = 'writer-articles'
  const [state, setState] = useState<State>(() => {
    const cached = readScreenCache<WriterArticle[]>(cacheKey)
    return cached ? { status: 'ready', articles: cached } : { status: 'loading' }
  })
  const [reload, setReload] = useState(0)

  useEffect(() => {
    let active = true
    getMyArticles()
      .then((articles) => {
        writeScreenCache(cacheKey, articles)
        if (active) setState({ status: 'ready', articles })
      })
      .catch(() => {
        deleteScreenCache(cacheKey)
        if (active) setState({ status: 'error' })
      })
    return () => { active = false }
  }, [reload])

  return (
    <div className="container-xxl st-admin st-article-admin">
      <header className="st-admin__head d-flex flex-wrap align-items-center justify-content-between gap-3">
        <div>
          <h1 className="st-admin__title">{t('My articles')}</h1>
          <p className="st-admin__intro">{t('Save your draft, then submit it from My articles. An administrator must approve publication.')}</p>
        </div>
        <a className="btn btn-st d-inline-flex align-items-center" href={appRoutes.newWriterArticle}
           onClick={(e) => followLink(e, appRoutes.newWriterArticle)}>{t('New article')}</a>
      </header>

      {notice && <p className="st-article-admin__notice" role="status">{t(notice)}</p>}
      <DelayedLoading active={state.status === 'loading'} text="Loading your articles…" />
      {state.status === 'error' && (
        <div className="st-app-state st-app-state--error" role="alert">
          <p>{t('Your articles could not be loaded. Check your connection, then try again.')}</p>
          <button type="button" className="btn btn-st-ghost" onClick={() => { setState({ status: 'loading' }); setReload((n) => n + 1) }}>
            {t('Try again')}
          </button>
        </div>
      )}
      {state.status === 'ready' && state.articles.length === 0 && (
        <div className="st-article-admin__panel">
          <h2 className="st-article-admin__heading">{t('No articles yet')}</h2>
          <p>{t('Create your first draft. It will stay private until approved.')}</p>
        </div>
      )}
      {state.status === 'ready' && state.articles.length > 0 && (
        <ul className="list-unstyled st-article-admin__list">
          {state.articles.map((article) => (
            <li className="st-article-admin__row" key={article.id}>
              <div className="st-article-admin__details">
                <h2 className="st-article-admin__heading">
                  <a href={appRoutes.writerArticle(article.id)} onClick={(e) => followLink(e, appRoutes.writerArticle(article.id))}>{article.title}</a>
                </h2>
                <p>{t(statusLabel(article.status))}</p>
              </div>
              <div className="st-article-admin__actions">
                <a className="btn btn-st-ghost" href={appRoutes.writerArticle(article.id)}
                   onClick={(e) => followLink(e, appRoutes.writerArticle(article.id))}>{t('View article')}</a>
                {article.editable && (
                  <a className="btn btn-st-ghost" href={appRoutes.editWriterArticle(article.id)}
                     onClick={(e) => followLink(e, appRoutes.editWriterArticle(article.id))}>{t('Edit')}</a>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
