// src/api/articles.ts — /api/articles : liste, détail, j’aime et commentaires.
// Contrat de ArticleListDto et ArticleDetailDto (backend-dotnet/…/DTOs/Articles/ArticleDtos.cs).
import { apiFetch, optionalAuthApiFetch } from './apiFetch'

export interface ArticleOption {
  id: number
  name: string
}

export interface ArticleSummary {
  slug: string
  title: string
  type: ArticleOption
  summary: string
  coverImageUrl: string | null
  /** Date de publication (UTC) */
  publishedAt: string
  tags: ArticleOption[]
  likeCount: number
  commentCount: number
  likedByCurrentUser: boolean
}

export interface ArticleList {
  articles: ArticleSummary[]
  types: ArticleOption[]
  tags: ArticleOption[]
  /** Filtres appliqués par le serveur ; null = tous (un Id inconnu devient null) */
  typeId: number | null
  tagId: number | null
}

/** Bloc du corps : texte brut, jamais interprété comme du HTML (ArticleBlockKind : 0 paragraphe, 1 titre, 2 liste). */
export interface ArticleBlock {
  kind: 0 | 1 | 2
  text: string
  items: string[]
}

export const blockKind = { paragraph: 0, heading: 1, list: 2 } as const

export interface ArticleComment {
  id: number
  authorName: string
  content: string
  createdAt: string
  canDelete: boolean
}

export interface ArticleLikeStatus {
  liked: boolean
  likeCount: number
}

export interface ArticleDetail extends Omit<ArticleSummary, 'commentCount'> {
  body: ArticleBlock[]
  related: ArticleSummary[]
  comments: ArticleComment[]
}

export function getArticles(type: number | null, tag: number | null): Promise<ArticleList> {
  const query = new URLSearchParams()
  if (type !== null) query.set('type', String(type))
  if (tag !== null) query.set('tag', String(tag))
  const search = query.toString()
  return optionalAuthApiFetch<ArticleList>(`/api/articles${search ? `?${search}` : ''}`)
}

export function getArticle(slug: string): Promise<ArticleDetail> {
  return optionalAuthApiFetch<ArticleDetail>(`/api/articles/${encodeURIComponent(slug)}`)
}

export function toggleArticleLike(slug: string): Promise<ArticleLikeStatus> {
  return apiFetch<ArticleLikeStatus>(`/api/articles/${encodeURIComponent(slug)}/like`, {
    method: 'POST',
  })
}

export function addArticleComment(slug: string, content: string): Promise<ArticleComment> {
  return apiFetch<ArticleComment>(`/api/articles/${encodeURIComponent(slug)}/comments`, {
    method: 'POST',
    body: JSON.stringify({ content }),
  })
}

export function deleteArticleComment(slug: string, commentId: number): Promise<void> {
  return apiFetch<void>(`/api/articles/${encodeURIComponent(slug)}/comments/${commentId}`, {
    method: 'DELETE',
  })
}
