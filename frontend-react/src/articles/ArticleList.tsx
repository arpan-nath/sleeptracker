// src/articles/ArticleList.tsx — liste des articles du client React (/app/articles, issue #86), mêmes contenus, classes
// et textes que Views/Articles/Index.cshtml, à partir de GET /api/articles. Les filtres (type, tag) sont dans l'adresse :
// partageable, et le bouton « précédent » revient au filtre d'avant. Un filtre s'applique dès qu'il change.
import { Fragment, useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { getArticles, toggleArticleLike, type ArticleList as ArticleListData } from '../api/articles'
import { signIn } from '../auth/auth'
import { useI18n } from '../i18n/context'
import { appRoutes, followLink, navigate, useLocation } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { deleteScreenCache, readScreenCache, writeScreenCache } from '../shell/screenCache'
import ArticleCardMeta from './ArticleCardMeta'
import { useArticleStyles } from './common'

type State =
  | { status: 'loading' }
  | { status: 'error' }
  | { status: 'ready'; data: ArticleListData }

function filterOf(search: string, name: 'type' | 'tag'): number | null {
  const value = Number(new URLSearchParams(search).get(name))
  return Number.isInteger(value) && value > 0 ? value : null
}

export default function ArticleList({ publicMode = false }: { publicMode?: boolean }) {
  useArticleStyles()
  const { t } = useI18n()
  const { search } = useLocation()
  const type = filterOf(search, 'type')
  const tag = filterOf(search, 'tag')
  const cacheKey = `articles:${publicMode ? 'pub' : 'auth'}:${type ?? ''}:${tag ?? ''}`
  const [state, setState] = useState<State>(() => {
    const cached = readScreenCache<ArticleListData>(cacheKey)
    return cached ? { status: 'ready', data: cached } : { status: 'loading' }
  })
  const [reload, setReload] = useState(0)
  const [pendingSlug, setPendingSlug] = useState<string | null>(null)
  const [likeError, setLikeError] = useState<string | null>(null)

  // Les résultats affichés restent pendant le rechargement d'un autre filtre ; une réponse remplacée est ignorée
  useEffect(() => {
    let isCurrent = true
    getArticles(type, tag)
      .then((data) => {
        writeScreenCache(cacheKey, data)
        if (isCurrent) setState({ status: 'ready', data })
      })
      .catch((error: unknown) => {
        deleteScreenCache(cacheKey)
        if (!isCurrent) return
        console.warn('Articles indisponibles', error instanceof ApiError ? error.status : error)
        setState((current) => (current.status === 'ready' ? current : { status: 'error' }))
      })
    return () => { isCurrent = false }
  }, [type, tag, reload, cacheKey])

  const filter = (next: { type?: number | null; tag?: number | null }) =>
    navigate(appRoutes.filteredArticles({ type, tag, ...next }))

  const onToggleLike = async (slug: string) => {
    if (publicMode) {
      void signIn()
      return
    }
    if (pendingSlug !== null) return
    setPendingSlug(slug)
    setLikeError(null)
    try {
      const updated = await toggleArticleLike(slug)
      deleteScreenCache(`article:auth:${slug}`)
      setState((current) => {
        if (current.status !== 'ready') return current
        const nextData: ArticleListData = {
          ...current.data,
          articles: current.data.articles.map((article) =>
            article.slug === slug
              ? { ...article, likeCount: updated.likeCount, likedByCurrentUser: updated.liked }
              : article),
        }
        writeScreenCache(cacheKey, nextData)
        return { status: 'ready', data: nextData }
      })
    } catch {
      setLikeError(t('Could not update your like. Please try again.'))
    } finally {
      setPendingSlug(null)
    }
  }

  return (
    <div className="container-xxl st-articles">
      <header className="st-articles__head">
        <h1 className="st-articles__title">{t('Articles')}</h1>
        <p className="st-articles__sub">{t('Practical guidance to understand sleep and improve your nights.')}</p>
      </header>

      <DelayedLoading active={state.status === 'loading'} text="Loading articles…" />
      {state.status === 'error' && (
        <div className="st-app-state st-app-state--error" role="alert">
          <p>{t('The articles could not be loaded. Check your connection, then try again.')}</p>
          <button type="button" className="btn btn-st-ghost"
                  onClick={() => { setState({ status: 'loading' }); setReload((n) => n + 1) }}>
            {t('Try again')}
          </button>
        </div>
      )}
      {state.status === 'ready' && (
        <Results
          data={state.data}
          publicMode={publicMode}
          pendingSlug={pendingSlug}
          likeError={likeError}
          onFilter={filter}
          onToggleLike={onToggleLike}
        />
      )}
    </div>
  )
}

function Results({ data, publicMode, pendingSlug, likeError, onFilter, onToggleLike }: {
  data: ArticleListData
  publicMode: boolean
  pendingSlug: string | null
  likeError: string | null
  onFilter: (next: { type?: number | null; tag?: number | null }) => void
  onToggleLike: (slug: string) => void
}) {
  const { t } = useI18n()
  const count = data.articles.length
  const filtered = data.typeId !== null || data.tagId !== null
  const clear = (
    <a className="btn btn-st-ghost st-filters__clear" href={appRoutes.articles}
       onClick={(e) => followLink(e, appRoutes.articles)}>
      {t('Clear filters')}
    </a>
  )

  return (
    <>
      <form className="st-card st-filters" onSubmit={(e) => e.preventDefault()}>
        <fieldset className="st-filters__types">
          <legend className="visually-hidden">{t('Type')}</legend>
          <div className="st-pills">
            <input className="st-pill__input" type="radio" name="type" value="" id="st-type-all"
                   checked={data.typeId === null} onChange={() => onFilter({ type: null })} />
            <label className="st-pill" htmlFor="st-type-all">{t('All')}</label>
            {data.types.map((type) => (
              <Fragment key={type.id}>
                <input className="st-pill__input" type="radio" name="type" value={type.id} id={`st-type-${type.id}`}
                       checked={data.typeId === type.id} onChange={() => onFilter({ type: type.id })} />
                <label className="st-pill" htmlFor={`st-type-${type.id}`}>{type.name}</label>
              </Fragment>
            ))}
          </div>
        </fieldset>
        <div className="st-filters__controls">
          <div className="st-filters__tag">
            <label className="visually-hidden" htmlFor="st-tag">{t('Tag')}</label>
            <select className="form-select st-filters__select" id="st-tag" value={data.tagId ?? ''}
                    onChange={(e) => onFilter({ tag: e.target.value ? Number(e.target.value) : null })}>
              <option value="">{t('All tags')}</option>
              {data.tags.map((tag) => <option key={tag.id} value={tag.id}>{tag.name}</option>)}
            </select>
          </div>
          {filtered && clear}
        </div>
      </form>

      <p className="st-articles__count" role="status">
        {count === 1 ? t('{0} article', count) : t('{0} articles', count)}
      </p>
      {likeError && <p className="st-article__inline-error" role="alert">{likeError}</p>}

      {count === 0 ? (
        <div className="st-card st-articles__empty">
          <p className="st-articles__empty-text">{t('No article for this filter.')}</p>
          {clear}
        </div>
      ) : (
        <ul className="st-article-grid list-unstyled">
          {data.articles.map((article) => {
            const likeCountLabel = article.likeCount === 1 ? t('{0} like', article.likeCount) : t('{0} likes', article.likeCount)
            const likeAriaLabel = publicMode
              ? `${t('Log in to like articles.')} (${likeCountLabel})`
              : `${article.likedByCurrentUser ? t('Remove like from this article') : t('Like this article')}: ${article.title}`
            const commentCountLabel = article.commentCount === 1
              ? t('{0} comment', article.commentCount)
              : t('{0} comments', article.commentCount)
            return (
              <li key={article.slug}>
                <article className="st-card st-article-card">
                  {article.coverImageUrl && (
                    <img className="st-article-card__cover" src={article.coverImageUrl} alt="" width={800} height={400}
                         loading="lazy" decoding="async" />
                  )}
                  <div className="st-article-card__body">
                    <ArticleCardMeta article={article} />
                    <h2 className="st-article-card__title">
                      <a className="st-article-card__link" href={appRoutes.article(article.slug)}
                         onClick={(e) => followLink(e, appRoutes.article(article.slug))}>
                        {article.title}
                      </a>
                    </h2>
                    <p className="st-article-card__summary">{article.summary}</p>
                    {article.tags.length > 0 && (
                      <ul className="st-tags list-unstyled" aria-label={t('Tags')}>
                        {article.tags.map((tag) => <li key={tag.id} className="st-tag">#{tag.name}</li>)}
                      </ul>
                    )}
                    <div className="st-article-card__footer">
                      <button
                        type="button"
                        className="st-like-btn"
                        aria-pressed={publicMode ? undefined : article.likedByCurrentUser}
                        aria-label={likeAriaLabel}
                        disabled={pendingSlug === article.slug}
                        onClick={() => onToggleLike(article.slug)}
                      >
                        <svg className="st-like-btn__icon" width="18" height="18" viewBox="0 0 24 24" fill="none"
                             stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                          <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                        </svg>
                        <span>{article.likeCount}</span>
                      </button>
                      <a
                        className="st-article-card__comments"
                        href={`${appRoutes.article(article.slug)}#comments`}
                        aria-label={`${commentCountLabel}: ${article.title}`}
                        onClick={(e) => followLink(e, `${appRoutes.article(article.slug)}#comments`)}
                      >
                        <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor"
                             strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                          <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
                        </svg>
                        <span>{article.commentCount}</span>
                      </a>
                    </div>
                  </div>
                </article>
              </li>
            )
          })}
        </ul>
      )}
    </>
  )
}
