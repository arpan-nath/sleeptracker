// src/api/articles.ts — GET /api/articles et /api/articles/{slug} (issue #86) : contrat de ArticleListDto et
// ArticleDetailDto (backend-dotnet/…/DTOs/Articles/ArticleDtos.cs). Noms de types déjà traduits par le serveur.
import { publicApiFetch } from './apiFetch'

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

export interface ArticleDetail extends ArticleSummary {
  body: ArticleBlock[]
  related: ArticleSummary[]
}

export function getArticles(type: number | null, tag: number | null): Promise<ArticleList> {
  const query = new URLSearchParams()
  if (type !== null) query.set('type', String(type))
  if (tag !== null) query.set('tag', String(tag))
  const search = query.toString()
  return publicApiFetch<ArticleList>(`/api/articles${search ? `?${search}` : ''}`)
}

export function getArticle(slug: string): Promise<ArticleDetail> {
  return publicApiFetch<ArticleDetail>(`/api/articles/${encodeURIComponent(slug)}`)
}
