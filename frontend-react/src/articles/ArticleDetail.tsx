// src/articles/ArticleDetail.tsx — un article dans le client React (/app/articles/{slug}, issue #86), mêmes contenus,
// classes et textes que Views/Articles/Details.cshtml, à partir de GET /api/articles/{slug}. Le corps arrive en blocs de
// texte brut : React encode tout, aucun HTML du contenu n'est interprété. Sans l'encart d'inscription (réservé aux visiteurs).
import { useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { blockKind, getArticle, type ArticleDetail as ArticleDetailData } from '../api/articles'
import { useI18n } from '../i18n/context'
import { appRoutes, articleSlugOf, followLink, useLocation } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { deleteScreenCache, readScreenCache, writeScreenCache } from '../shell/screenCache'
import ArticleCardMeta from './ArticleCardMeta'
import { useArticleStyles, usePublishedOn } from './common'

type State =
  | { status: 'loading' }
  | { status: 'error' }
  | { status: 'notFound' }
  | { status: 'ready'; article: ArticleDetailData }

export default function ArticleDetail() {
  useArticleStyles()
  const { t } = useI18n()
  const { pathname } = useLocation()
  const slug = articleSlugOf(pathname) ?? ''
  const cacheKey = `article:${slug}`
  const [state, setState] = useState<State>(() => {
    const cached = readScreenCache<ArticleDetailData>(cacheKey)
    return cached ? { status: 'ready', article: cached } : { status: 'loading' }
  })
  const [reload, setReload] = useState(0)

  useEffect(() => {
    let isCurrent = true
    getArticle(slug)
      .then((article) => {
        writeScreenCache(cacheKey, article)
        if (isCurrent) setState({ status: 'ready', article })
      })
      .catch((error: unknown) => {
        deleteScreenCache(cacheKey)
        if (!isCurrent) return
        if (error instanceof ApiError && error.status === 404) { setState({ status: 'notFound' }); return }
        console.warn('Article indisponible', error instanceof ApiError ? error.status : error)
        setState({ status: 'error' })
      })
    return () => { isCurrent = false }
  }, [slug, reload, cacheKey])

  // Titre de l'onglet : celui de l'article une fois chargé, sinon « Articles » (dans la langue choisie)
  const title = state.status === 'ready' ? state.article.title : t('Articles')
  useEffect(() => {
    document.title = `${title} - SleepTrack`
  }, [title])

  const back = (
    <a className="btn btn-st-ghost" href={appRoutes.articles} onClick={(e) => followLink(e, appRoutes.articles)}>
      {t('Back to articles')}
    </a>
  )

  if (state.status === 'ready') return <Article article={state.article} />
  return (
    <div className="container-xxl st-article">
      <Breadcrumb current={state.status === 'notFound' ? t('Article not found') : null} />
      {state.status === 'loading' && (
        <>
          <h1 className="st-app-screen__title">{t('Articles')}</h1>
          <DelayedLoading active text="Loading the article…" />
        </>
      )}
      {state.status === 'error' && (
        <>
          <h1 className="st-app-screen__title">{t('Articles')}</h1>
          <div className="st-app-state st-app-state--error" role="alert">
            <p>{t('This article could not be loaded. Check your connection, then try again.')}</p>
            <button type="button" className="btn btn-st-ghost"
                    onClick={() => { setState({ status: 'loading' }); setReload((n) => n + 1) }}>
              {t('Try again')}
            </button>
          </div>
        </>
      )}
      {state.status === 'notFound' && (
        <div className="st-card st-articles__empty">
          <h1 className="st-article__cta-title">{t('Article not found')}</h1>
          <p className="st-articles__empty-text">{t('It may have been unpublished or its address may have changed.')}</p>
          {back}
        </div>
      )}
    </div>
  )
}

function Breadcrumb({ current }: { current: string | null }) {
  const { t } = useI18n()
  return (
    <nav aria-label={t('Breadcrumb')}>
      <ol className="st-breadcrumb list-unstyled">
        <li><a href={appRoutes.articles} onClick={(e) => followLink(e, appRoutes.articles)}>{t('Articles')}</a></li>
        {current && <li aria-current="page">{current}</li>}
      </ol>
    </nav>
  )
}

function Article({ article }: { article: ArticleDetailData }) {
  const { t } = useI18n()
  const date = usePublishedOn()(article.publishedAt)
  const byType = appRoutes.filteredArticles({ type: article.type.id })

  return (
    <div className="container-xxl st-article">
      <Breadcrumb current={article.title} />

      <article className="st-article__main">
        <header className="st-article__head">
          <p className="st-article__meta">
            <a className="st-chip st-chip--link" href={byType} onClick={(e) => followLink(e, byType)}>{article.type.name}</a>
            <time dateTime={date.dateTime}>{date.label}</time>
          </p>
          <h1 className="st-article__title">{article.title}</h1>
          <p className="st-article__lead">{article.summary}</p>
        </header>

        {article.coverImageUrl && (
          <img className="st-article__cover" src={article.coverImageUrl} alt="" width={800} height={400} decoding="async" />
        )}

        <div className="st-article__body">
          {article.body.map((block, i) =>
            block.kind === blockKind.heading ? <h2 key={i}>{block.text}</h2>
              : block.kind === blockKind.list ? <ul key={i}>{block.items.map((item, j) => <li key={j}>{item}</li>)}</ul>
              : <p key={i}>{block.text}</p>)}
        </div>

        {article.tags.length > 0 && (
          <ul className="st-tags st-tags--links list-unstyled" aria-label={t('Tags')}>
            {article.tags.map((tag) => {
              const byTag = appRoutes.filteredArticles({ tag: tag.id })
              return <li key={tag.id}><a className="st-tag" href={byTag} onClick={(e) => followLink(e, byTag)}>#{tag.name}</a></li>
            })}
          </ul>
        )}

        <p className="st-article__disclaimer">{t('General information, not medical advice.')}</p>
      </article>

      {article.related.length > 0 && (
        <section className="st-related" aria-labelledby="st-related-title">
          <h2 className="st-related__title" id="st-related-title">{t('Related articles')}</h2>
          <ul className="st-related__list list-unstyled">
            {article.related.map((related) => (
              <li key={related.slug} className="st-card st-related__item">
                <ArticleCardMeta article={related} />
                <h3 className="st-related__item-title">
                  <a className="st-article-card__link" href={appRoutes.article(related.slug)}
                     onClick={(e) => followLink(e, appRoutes.article(related.slug))}>
                    {related.title}
                  </a>
                </h3>
                <p className="st-article-card__summary">{related.summary}</p>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}
