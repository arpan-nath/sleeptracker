// src/writer/common.ts — éléments partagés par les écrans « Mes articles » (issue #86) : feuilles de l'app Razor
// (admin.css, admin-articles.css, comme Views/WriterArticles), libellé d'état et messages après une action.
import adminArticlesCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin-articles.css?inline'
import adminCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin.css?inline'
import { articleStatus, type ArticleStatus } from '../api/writerArticles'
import type { MessageKey } from '../i18n/messages'
import { usePageStyles } from '../usePageStyles'

export function useWriterStyles(): void {
  usePageStyles(`${adminCss}\n${adminArticlesCss}`)
}

/** Même libellé que Razor : « Refusé » a sa propre clé, les autres états portent le nom de l'état. */
export function statusLabel(status: ArticleStatus): MessageKey {
  switch (status) {
    case articleStatus.rejected: return 'Rejected article status'
    case articleStatus.submitted: return 'Submitted'
    case articleStatus.published: return 'Published'
    default: return 'Draft'
  }
}

/** Messages après une action, transmis dans l'adresse (?notice=…), comme TempData["WriterArticleStatus"] et sa liste blanche. */
export const notices = {
  saved: 'Article saved as a draft.',
  updated: 'Article updated.',
  submitted: 'Article submitted for review.',
  changed: 'The article changed. Reload it before trying again.',
} as const satisfies Record<string, MessageKey>

export type Notice = keyof typeof notices

export function noticeOf(search: string): MessageKey | null {
  const value = new URLSearchParams(search).get('notice')
  return value && value in notices ? notices[value as Notice] : null
}
