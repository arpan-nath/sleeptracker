// src/articles/ArticleDetail.tsx — un article dans le client React (/app/articles/{slug}, issue #86), mêmes contenus,
// classes et textes que Views/Articles/Details.cshtml, à partir de GET /api/articles/{slug}. Le corps arrive en blocs de
// texte brut : React encode tout, aucun HTML du contenu n'est interprété. Inclut les j’aime et les commentaires.
import { useEffect, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiFetch'
import {
  addArticleComment,
  blockKind,
  deleteArticleComment,
  getArticle,
  toggleArticleLike,
  type ArticleDetail as ArticleDetailData,
} from '../api/articles'
import { signIn } from '../auth/auth'
import { useI18n } from '../i18n/context'
import { appRoutes, articleSlugOf, followLink, useLocation } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { deleteScreenCache, readScreenCache, writeScreenCache } from '../shell/screenCache'
import ArticleCardMeta from './ArticleCardMeta'
import { useArticleStyles, usePublishedOn } from './common'

const MAX_COMMENT_LENGTH = 2000

type State =
  | { status: 'loading' }
  | { status: 'error' }
  | { status: 'notFound' }
  | { status: 'ready'; article: ArticleDetailData }

function initialsOf(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean)
  if (parts.length >= 2) return `${parts[0][0]}${parts[1][0]}`.toUpperCase()
  return (parts[0]?.[0] ?? 'S').toUpperCase()
}

export default function ArticleDetail({ publicMode = false }: { publicMode?: boolean }) {
  useArticleStyles()
  const { t } = useI18n()
  const { pathname } = useLocation()
  const slug = articleSlugOf(pathname) ?? ''
  const cacheKey = `article:${publicMode ? 'pub' : 'auth'}:${slug}`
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

  // Défilement vers #comments si on arrive depuis le compteur de commentaires d'une carte
  useEffect(() => {
    if (state.status === 'ready' && window.location.hash === '#comments') {
      document.getElementById('comments')?.scrollIntoView({ behavior: 'auto' })
    }
  }, [state.status, slug])

  const updateArticle = (updater: (article: ArticleDetailData) => ArticleDetailData) => {
    setState((current) => {
      if (current.status !== 'ready') return current
      const next = updater(current.article)
      writeScreenCache(cacheKey, next)
      return { status: 'ready', article: next }
    })
  }

  const back = (
    <a className="btn btn-st-ghost" href={appRoutes.articles} onClick={(e) => followLink(e, appRoutes.articles)}>
      {t('Back to articles')}
    </a>
  )

  if (state.status === 'ready') {
    return <Article article={state.article} publicMode={publicMode} onUpdate={updateArticle} />
  }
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

function Article({ article, publicMode, onUpdate }: {
  article: ArticleDetailData
  publicMode: boolean
  onUpdate: (updater: (article: ArticleDetailData) => ArticleDetailData) => void
}) {
  const { t } = useI18n()
  const formatPublished = usePublishedOn()
  const date = formatPublished(article.publishedAt)
  const byType = appRoutes.filteredArticles({ type: article.type.id })

  const [liking, setLiking] = useState(false)
  const [likeError, setLikeError] = useState<string | null>(null)
  const [draft, setDraft] = useState('')
  const [posting, setPosting] = useState(false)
  const [fieldError, setFieldError] = useState<string | null>(null)
  const [commentStatus, setCommentStatus] = useState<{ text: string; isError: boolean } | null>(null)
  const [deletingId, setDeletingId] = useState<number | null>(null)

  const comments = article.comments ?? []
  const commentCount = comments.length
  const commentCountLabel = commentCount === 1 ? t('{0} comment', commentCount) : t('{0} comments', commentCount)
  const likeCountLabel = article.likeCount === 1 ? t('{0} like', article.likeCount) : t('{0} likes', article.likeCount)
  const signUpUrl = `/Identity/Account/Register?returnUrl=${encodeURIComponent(window.location.pathname + window.location.search)}`

  const onToggleLike = async () => {
    if (publicMode) {
      void signIn()
      return
    }
    if (liking) return
    setLiking(true)
    setLikeError(null)
    try {
      const updated = await toggleArticleLike(article.slug)
      onUpdate((current) => ({ ...current, likeCount: updated.likeCount, likedByCurrentUser: updated.liked }))
    } catch {
      setLikeError(t('Could not update your like. Please try again.'))
    } finally {
      setLiking(false)
    }
  }

  const onSubmitComment = async (event: FormEvent) => {
    event.preventDefault()
    if (posting) return
    const trimmed = draft.trim()
    if (!trimmed) {
      setFieldError(t('Write a comment before posting.'))
      return
    }
    if (trimmed.length > MAX_COMMENT_LENGTH) {
      setFieldError(t('A comment cannot exceed 2000 characters.'))
      return
    }
    setPosting(true)
    setFieldError(null)
    setCommentStatus(null)
    try {
      const created = await addArticleComment(article.slug, trimmed)
      onUpdate((current) => ({ ...current, comments: [created, ...(current.comments ?? [])] }))
      setDraft('')
      setCommentStatus({ text: t('Your comment has been posted.'), isError: false })
    } catch (error: unknown) {
      if (error instanceof ApiError && error.status === 422) {
        setFieldError(error.fieldErrors.content?.[0] ?? error.title ?? t('Check your comment before posting.'))
      } else {
        setCommentStatus({ text: t('Could not post your comment. Please try again.'), isError: true })
      }
    } finally {
      setPosting(false)
    }
  }

  const onDeleteComment = async (commentId: number) => {
    if (deletingId !== null) return
    setDeletingId(commentId)
    setCommentStatus(null)
    try {
      await deleteArticleComment(article.slug, commentId)
      onUpdate((current) => ({
        ...current,
        comments: (current.comments ?? []).filter((comment) => comment.id !== commentId),
      }))
      setCommentStatus({ text: t('Your comment has been deleted.'), isError: false })
    } catch {
      setCommentStatus({ text: t('Could not delete this comment. Please try again.'), isError: true })
    } finally {
      setDeletingId(null)
    }
  }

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

        <div className="st-article__actions">
          <button
            type="button"
            className="st-like-btn"
            aria-pressed={publicMode ? undefined : article.likedByCurrentUser}
            aria-label={publicMode
              ? `${t('Log in to like this article and leave a comment.')} (${likeCountLabel})`
              : (article.likedByCurrentUser ? t('Remove like from this article') : t('Like this article'))}
            disabled={liking}
            onClick={onToggleLike}
          >
            <svg className="st-like-btn__icon" width="18" height="18" viewBox="0 0 24 24" fill="none"
                 stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
            </svg>
            <span>{!publicMode && article.likedByCurrentUser ? t('Liked') : t('Like')}</span>
            <span>{article.likeCount}</span>
          </button>

          <a className="st-article__comments-jump" href="#comments">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor"
                 strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z" />
            </svg>
            <span>{commentCountLabel}</span>
          </a>
        </div>
        {likeError && <p className="st-article__inline-error" role="alert">{likeError}</p>}

        <p className="st-article__disclaimer">{t('General information, not medical advice.')}</p>
      </article>

      <section className="st-comments" id="comments" aria-labelledby="st-comments-title">
        <div className="st-comments__head">
          <h2 className="st-comments__title" id="st-comments-title">{t('Comments')}</h2>
          <span className="st-comments__count">{commentCountLabel}</span>
        </div>

        {commentStatus && (
          <p
            className={`st-comments__status${commentStatus.isError ? ' st-comments__status--error' : ''}`}
            role={commentStatus.isError ? 'alert' : 'status'}
          >
            {commentStatus.text}
          </p>
        )}

        {publicMode ? (
          <div className="st-card st-comments__signin">
            <p className="st-comments__signin-text">{t('Log in to like this article and leave a comment.')}</p>
            <div className="st-comments__signin-actions">
              <button type="button" className="btn btn-st" onClick={() => void signIn()}>
                {t('Log in')}
              </button>
              <a className="btn btn-st-ghost" href={signUpUrl}>
                {t('Create my account')}
              </a>
            </div>
          </div>
        ) : (
          <form className="st-card st-comment-form" onSubmit={onSubmitComment} noValidate>
            <label className="st-comment-form__label" htmlFor="st-comment-content">{t('Add a comment')}</label>
            <textarea
              className="form-control st-comment-form__input"
              id="st-comment-content"
              rows={3}
              maxLength={MAX_COMMENT_LENGTH}
              value={draft}
              onChange={(event) => {
                setDraft(event.target.value)
                if (fieldError) setFieldError(null)
              }}
              placeholder={t('Share your thoughts or experience…')}
              aria-invalid={fieldError ? 'true' : undefined}
              aria-describedby={fieldError ? 'st-comment-error st-comment-counter' : 'st-comment-counter'}
              disabled={posting}
            />
            {fieldError && (
              <p className="st-comment-form__error" id="st-comment-error" role="alert">{fieldError}</p>
            )}
            <div className="st-comment-form__foot">
              <p className="st-comment-form__counter" id="st-comment-counter">
                {t('{0} / {1} characters', draft.length, MAX_COMMENT_LENGTH)}
              </p>
              <button type="submit" className="btn btn-st" disabled={posting}>
                {posting ? t('Posting…') : t('Post comment')}
              </button>
            </div>
          </form>
        )}

        {commentCount === 0 ? (
          <p className="st-comments__empty">{t('No comments yet. Be the first to share your thoughts.')}</p>
        ) : (
          <ol className="st-comment-list list-unstyled">
            {comments.map((comment) => {
              const commentDate = formatPublished(comment.createdAt)
              return (
                <li key={comment.id} className="st-card st-comment">
                  <div className="st-comment__head">
                    <div className="st-comment__who">
                      <span className="st-comment__avatar" aria-hidden="true">{initialsOf(comment.authorName)}</span>
                      <div className="st-comment__meta">
                        <span className="st-comment__author">{comment.authorName}</span>
                        <time className="st-comment__date" dateTime={commentDate.dateTime}>{commentDate.label}</time>
                      </div>
                    </div>
                    {comment.canDelete && !publicMode && (
                      <button
                        type="button"
                        className="btn btn-st-ghost st-comment__delete"
                        aria-label={t('Delete comment')}
                        disabled={deletingId === comment.id}
                        onClick={() => void onDeleteComment(comment.id)}
                      >
                        {deletingId === comment.id ? t('Deleting…') : t('Delete')}
                      </button>
                    )}
                  </div>
                  <p className="st-comment__body">{comment.content}</p>
                </li>
              )
            })}
          </ol>
        )}
      </section>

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
