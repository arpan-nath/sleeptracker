// src/api/writerArticles.ts — « Mes articles » du rédacteur (issue #86) : Controllers/Api/WriterArticlesApiController.cs.
import { apiFetch } from './apiFetch'

/** ArticleStatus : 0 brouillon, 1 soumis, 2 publié, 3 refusé. */
export const articleStatus = { draft: 0, submitted: 1, published: 2, rejected: 3 } as const
export type ArticleStatus = (typeof articleStatus)[keyof typeof articleStatus]

export interface WriterArticle {
  id: number
  title: string
  slug: string
  typeId: number
  typeName: string
  summary: string
  body: string
  coverImageUrl: string | null
  tags: string[]
  status: ArticleStatus
  rejectionReason: string | null
  /** Brouillon ou refusé : l'auteur peut le modifier et le soumettre. */
  editable: boolean
}

export interface ArticleInput {
  title: string
  slug: string
  typeId: number | null
  summary: string
  body: string
  coverImageUrl: string
  tagsText: string
}

const endpoint = '/api/writer/articles'

export const getMyArticles = () => apiFetch<WriterArticle[]>(endpoint)
export const getMyArticle = (id: number) => apiFetch<WriterArticle>(`${endpoint}/${id}`)
export const getArticleTypes = () => apiFetch<Array<{ id: number; name: string }>>(`${endpoint}/types`)

export function saveArticle(id: number | null, input: ArticleInput): Promise<void> {
  const body = JSON.stringify({ ...input, slug: input.slug || null, coverImageUrl: input.coverImageUrl || null })
  return apiFetch<void>(id === null ? endpoint : `${endpoint}/${id}`, { method: id === null ? 'POST' : 'PUT', body })
}

export const submitArticle = (id: number) => apiFetch<WriterArticle>(`${endpoint}/${id}/submit`, { method: 'POST' })
