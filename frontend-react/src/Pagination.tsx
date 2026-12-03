import { useI18n } from './i18n/context'

export default function Pagination({ page, pageCount, setPage }: {
  page: number
  pageCount: number
  setPage: (page: number) => void
}) {
  const { t } = useI18n()
  if (pageCount < 2) return null

  return (
    <div className="st-pagination" role="group" aria-label={t('Pagination')}>
      <button className="btn btn-st-ghost" type="button" aria-disabled={page === 1}
              onClick={() => { if (page > 1) setPage(page - 1) }}>
        {t('Previous page')}
      </button>
      <span className="st-pagination__status" aria-live="polite">{t('Page {0} of {1}', page, pageCount)}</span>
      <button className="btn btn-st-ghost" type="button" aria-disabled={page === pageCount}
              onClick={() => { if (page < pageCount) setPage(page + 1) }}>
        {t('Next page')}
      </button>
    </div>
  )
}
