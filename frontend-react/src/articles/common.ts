// src/articles/common.ts — éléments partagés par la liste et le détail des articles (issue #86) : feuille de style de
// l'app Razor (articles.css) et date de publication, comme dans Views/Articles.
import articlesCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/articles.css?inline'
import { useI18n } from '../i18n/context'
import { usePageStyles } from '../usePageStyles'

export function useArticleStyles(): void {
  usePageStyles(articlesCss)
}

/** « 4 décembre 2026 » : date de publication (UTC, comme la vue Razor), au format de la langue choisie. */
export function usePublishedOn(): (iso: string) => { label: string; dateTime: string } {
  const { lang } = useI18n()
  const format = new Intl.DateTimeFormat(lang, { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' })
  return (iso) => {
    const date = new Date(iso.endsWith('Z') ? iso : `${iso}Z`)
    return { label: format.format(date), dateTime: date.toISOString().slice(0, 10) }
  }
}
