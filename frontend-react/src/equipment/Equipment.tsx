import { Fragment, useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { getEquipment, type EquipmentList } from '../api/equipment'
import { backendRoutes } from '../dashboard/routes'
import { useI18n } from '../i18n/context'
import { appRoutes, followLink, navigate, useLocation } from '../router'
import { DelayedLoading } from '../shell/DelayedLoading'
import { deleteScreenCache, readScreenCache, writeScreenCache } from '../shell/screenCache'
import { useEquipmentStyles } from './common'

type State =
  | { status: 'loading' }
  | { status: 'error' }
  | { status: 'ready'; data: EquipmentList }

function categoriesOf(search: string): number[] {
  const query = new URLSearchParams(search)
  const raw = [...query.getAll('categoryIds'), ...query.getAll('categoryId')]
  return [...new Set(raw.map(Number).filter((id) => Number.isInteger(id) && id > 0))]
}

export default function Equipment() {
  useEquipmentStyles()
  const { lang, t } = useI18n()
  const { search } = useLocation()
  const selectedCategoryIds = categoriesOf(search)
  const filterKey = selectedCategoryIds.join(',')
  const cacheKey = `equipment:${lang}:${filterKey}`
  const [state, setState] = useState<State>(() => {
    const cached = readScreenCache<EquipmentList>(cacheKey)
    return cached ? { status: 'ready', data: cached } : { status: 'loading' }
  })
  const [reload, setReload] = useState(0)

  useEffect(() => {
    let isCurrent = true
    const categoryIds = filterKey ? filterKey.split(',').map(Number) : []
    getEquipment(categoryIds, lang)
      .then((data) => {
        writeScreenCache(cacheKey, data)
        if (isCurrent) setState({ status: 'ready', data })
      })
      .catch((error: unknown) => {
        deleteScreenCache(cacheKey)
        if (!isCurrent) return
        console.warn('Matériel indisponible', error instanceof ApiError ? error.status : error)
        setState((current) => (current.status === 'ready' ? current : { status: 'error' }))
      })
    return () => { isCurrent = false }
  }, [filterKey, lang, reload, cacheKey])

  const toggleCategory = (id: number, checked: boolean) => {
    const next = new Set(categoriesOf(search))
    if (checked) next.add(id)
    else next.delete(id)
    navigate(appRoutes.filteredEquipment([...next]))
  }

  return (
    <div className="container-xxl st-equipment">
      <header className="st-equipment__head">
        <h1 className="st-equipment__title">{t('Equipment for better sleep')}</h1>
        <p className="st-equipment__sub">
          {t('A selection of everyday products for a darker, quieter and more comfortable bedroom.')}
        </p>
      </header>

      <aside className="st-card st-disclosure" aria-label={t('Affiliate disclosure')}>
        <svg className="st-disclosure__icon" width="20" height="20" viewBox="0 0 24 24" fill="none"
             stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <circle cx="12" cy="12" r="10" /><path d="M12 16v-4" /><path d="M12 8h.01" />
        </svg>
        <p className="st-disclosure__text">
          {t('Affiliate links: SleepTrack may receive a commission if you buy through these links, at no extra cost to you.')}
          {' '}<strong>{t('Does not replace the advice of a health professional.')}</strong>
        </p>
      </aside>

      <DelayedLoading active={state.status === 'loading'} text="Loading equipment…" />
      {state.status === 'error' && (
        <div className="st-app-state st-app-state--error" role="alert">
          <p>{t('The equipment could not be loaded. Check your connection, then try again.')}</p>
          <button type="button" className="btn btn-st-ghost"
                  onClick={() => { setState({ status: 'loading' }); setReload((value) => value + 1) }}>
            {t('Try again')}
          </button>
        </div>
      )}
      {state.status === 'ready' && <Results data={state.data} selectedCategoryIds={selectedCategoryIds} onToggle={toggleCategory} />}
    </div>
  )
}

function Results({ data, selectedCategoryIds, onToggle }: {
  data: EquipmentList
  selectedCategoryIds: number[]
  onToggle: (id: number, checked: boolean) => void
}) {
  const { t } = useI18n()
  const count = data.items.length
  const allSelected = selectedCategoryIds.length === 0
  const clearFilters = (
    <a className="btn btn-st-ghost st-filters__clear" href={appRoutes.equipment}
       onClick={(event) => followLink(event, appRoutes.equipment)}>
      {t('Clear filters')}
    </a>
  )

  return (
    <>
      <form className="st-card st-filters" onSubmit={(event) => event.preventDefault()}>
        <fieldset className="st-filters__types">
          <legend className="visually-hidden">{t('Category')}</legend>
          <div className="st-pills">
            <a className={'st-pill' + (allSelected ? ' st-pill--active' : '')}
               href={appRoutes.equipment} aria-current={allSelected ? 'true' : undefined}
               onClick={(event) => {
                 if (allSelected) event.preventDefault()
                 else followLink(event, appRoutes.equipment)
               }}>
              {t('All')}
            </a>
            {data.categories.map((category) => (
              <Fragment key={category.id}>
                <input className="st-pill__input" type="checkbox" name="categoryIds"
                       value={category.id} id={'st-cat-' + category.id}
                       checked={selectedCategoryIds.includes(category.id)}
                       onChange={(event) => onToggle(category.id, event.target.checked)} />
                <label className="st-pill" htmlFor={'st-cat-' + category.id}>
                  <svg className="st-pill__check" width="16" height="16" viewBox="0 0 24 24" fill="none"
                       stroke="currentColor" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M20 6 9 17l-5-5" />
                  </svg>
                  {category.name}
                </label>
              </Fragment>
            ))}
          </div>
        </fieldset>
        {!allSelected && clearFilters}
      </form>

      <p className="st-equipment__count" role="status">
        {count === 1 ? t('{0} product', count) : t('{0} products', count)}
      </p>

      {count === 0 ? (
        <div className="st-card st-equipment__empty">
          <p className="st-equipment__empty-text">{t('No product in this category.')}</p>
          <a className="btn btn-st-ghost" href={appRoutes.equipment}
             onClick={(event) => followLink(event, appRoutes.equipment)}>
            {t('Show all')}
          </a>
        </div>
      ) : (
        <ul className="st-product-grid list-unstyled">
          {data.items.map((item) => (
            <li key={item.id}>
              <article className="st-card st-product" aria-labelledby={'st-product-' + item.id}>
                <div className="st-product__media">
                  {item.imageUrl ? (
                    <img className="st-product__image" src={item.imageUrl} alt={item.name} lang={item.language} width="400" height="300"
                         loading="lazy" decoding="async" />
                  ) : (
                    <svg className="st-product__placeholder" width="40" height="40" viewBox="0 0 24 24" fill="none"
                         stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
                    </svg>
                  )}
                </div>
                <div className="st-product__body">
                  <p className="st-product__category"><span className="st-chip">{item.category.name}</span></p>
                  <h2 className="st-product__name" id={'st-product-' + item.id} lang={item.language}>{item.name}</h2>
                  <p className="st-product__description" lang={item.language}>{item.description}</p>
                  <a className="btn btn-st st-product__cta" href={backendRoutes.equipmentMerchant(item.id)}
                     target="_blank" rel="sponsored noopener">
                    {t('See at the merchant')}{' '}
                    <span className="visually-hidden">: <span lang={item.language}>{item.name}</span> {t('(opens in a new tab)')}</span>
                    <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
                         strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                      <path d="M15 3h6v6" /><path d="M10 14 21 3" />
                      <path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" />
                    </svg>
                  </a>
                </div>
              </article>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
