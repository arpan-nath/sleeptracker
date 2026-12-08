import { Fragment, useEffect, useState } from 'react'
import { ApiError } from '../api/apiFetch'
import { getEquipment, toggleEquipmentLike, type EquipmentList } from '../api/equipment'
import { signIn } from '../auth/auth'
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

export default function Equipment({ publicMode = false }: { publicMode?: boolean }) {
  useEquipmentStyles()
  const { lang, t } = useI18n()
  const { search } = useLocation()
  const selectedCategoryIds = categoriesOf(search)
  const filterKey = selectedCategoryIds.join(',')
  const cacheKey = `equipment:${publicMode ? 'pub' : 'auth'}:${lang}:${filterKey}`
  const [state, setState] = useState<State>(() => {
    const cached = readScreenCache<EquipmentList>(cacheKey)
    return cached ? { status: 'ready', data: cached } : { status: 'loading' }
  })
  const [reload, setReload] = useState(0)
  const [pendingId, setPendingId] = useState<number | null>(null)
  const [likeError, setLikeError] = useState<string | null>(null)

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

  const onToggleLike = async (id: number) => {
    if (publicMode) {
      void signIn()
      return
    }
    if (pendingId !== null) return
    setPendingId(id)
    setLikeError(null)
    try {
      const updated = await toggleEquipmentLike(id)
      setState((current) => {
        if (current.status !== 'ready') return current
        const nextData: EquipmentList = {
          ...current.data,
          items: current.data.items.map((item) =>
            item.id === id ? { ...item, likeCount: updated.likeCount, likedByCurrentUser: updated.liked } : item),
        }
        writeScreenCache(cacheKey, nextData)
        return { status: 'ready', data: nextData }
      })
    } catch {
      setLikeError(t('Could not update your like. Please try again.'))
    } finally {
      setPendingId(null)
    }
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
      {state.status === 'ready' && (
        <Results
          data={state.data}
          selectedCategoryIds={selectedCategoryIds}
          publicMode={publicMode}
          pendingId={pendingId}
          likeError={likeError}
          onToggle={toggleCategory}
          onToggleLike={onToggleLike}
        />
      )}
    </div>
  )
}

function Results({ data, selectedCategoryIds, publicMode, pendingId, likeError, onToggle, onToggleLike }: {
  data: EquipmentList
  selectedCategoryIds: number[]
  publicMode: boolean
  pendingId: number | null
  likeError: string | null
  onToggle: (id: number, checked: boolean) => void
  onToggleLike: (id: number) => void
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
      {likeError && <p className="st-equipment__like-error" role="alert">{likeError}</p>}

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
          {data.items.map((item) => {
            const likeCountLabel = item.likeCount === 1 ? t('{0} like', item.likeCount) : t('{0} likes', item.likeCount)
            const likeAriaLabel = publicMode
              ? `${t('Log in to like products.')} (${likeCountLabel})`
              : `${item.likedByCurrentUser ? t('Remove like from this product') : t('Like this product')}: ${item.name}`
            return (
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
                    <div className="st-product__top">
                      <p className="st-product__category"><span className="st-chip">{item.category.name}</span></p>
                      <button
                        type="button"
                        className="st-like-btn"
                        aria-pressed={publicMode ? undefined : item.likedByCurrentUser}
                        aria-label={likeAriaLabel}
                        disabled={pendingId === item.id}
                        onClick={() => void onToggleLike(item.id)}
                      >
                        <svg className="st-like-btn__icon" width="18" height="18" viewBox="0 0 24 24" fill="none"
                             stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                          <path d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" />
                        </svg>
                        <span>{item.likeCount}</span>
                      </button>
                    </div>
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
            )
          })}
        </ul>
      )}
    </>
  )
}
