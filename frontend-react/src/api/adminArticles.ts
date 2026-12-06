import { apiFetch } from './apiFetch'
import type { ArticleInput, ArticleStatus } from './writerArticles'
export interface AdminArticle {
  id: number; title: string; slug: string; typeId: number; summary: string; body: string
  coverImageUrl: string | null; tags: string[]; status: ArticleStatus; publishedAt: string | null
  requiresReview: boolean; rejectionReason: string | null; submissionToken: string | null
}
export interface ArticlePage { items: AdminArticle[]; page: number; pageCount: number; total: number; utcNow: string; types: Array<{ id: number; name: string }> }
const endpoint = '/api/admin/articles'
export const getAdminArticles = (query: string) => apiFetch<ArticlePage>(`${endpoint}${query}`)
export const getAdminArticle = (id: number) => apiFetch<{ article: AdminArticle; canReview: boolean }>(`${endpoint}/${id}`)
export const getAdminArticleTypes = () => apiFetch<Array<{ id: number; name: string }>>(`${endpoint}/types`)
export const saveAdminArticle = (id: number | null, input: ArticleInput) => apiFetch<void>(id === null ? endpoint : `${endpoint}/${id}`, { method: id === null ? 'POST' : 'PUT', body: JSON.stringify(input) })
export const publishAdminArticle = (id: number, published: boolean) => apiFetch<void>(`${endpoint}/${id}/${published ? 'publish' : 'unpublish'}`, { method: 'POST' })
export const deleteAdminArticle = (id: number) => apiFetch<void>(`${endpoint}/${id}`, { method: 'DELETE' })
export const reviewAdminArticle = (id: number, accepted: boolean, reason: string, submissionToken: string | null) => apiFetch<void>(`${endpoint}/${id}/review`, { method: 'POST', body: JSON.stringify({ accepted, reason, submissionToken }) })
