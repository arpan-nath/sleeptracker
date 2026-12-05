// src/articles/ArticleCardMeta.tsx — type et date au-dessus du titre d'une carte d'article (liste et articles liés),
// comme .st-article-card__meta dans Views/Articles (issue #86).
import type { ArticleSummary } from '../api/articles'
import { usePublishedOn } from './common'

export default function ArticleCardMeta({ article }: { article: ArticleSummary }) {
  const date = usePublishedOn()(article.publishedAt)
  return (
    <p className="st-article-card__meta">
      <span className="st-chip">{article.type.name}</span>
      <time dateTime={date.dateTime}>{date.label}</time>
    </p>
  )
}
