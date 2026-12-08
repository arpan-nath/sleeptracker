import { appRoutes, navigate, useLocation } from '../router'
import { useEffect, useRef, useState, type Ref } from 'react'
import { ApiError } from '../api/apiFetch'
import { createCreditCheckout, getCredits, type CreditTransactionType, type CreditsOverview } from '../api/credits'
import { useI18n } from '../i18n/context'
import type { MessageKey } from '../i18n/messages'
import { DelayedLoading } from '../shell/DelayedLoading'
import { deleteScreenCache, readScreenCache, writeScreenCache } from '../shell/screenCache'
import { useCreditsStyles } from './common'
import { returnNoticeOf, withoutPaymentReturn } from './paymentReturn'

type PageState =
  | { status: 'loading' }
  | { status: 'error' }
  | { status: 'ready'; data: CreditsOverview }

const typeLabels: Record<CreditTransactionType, MessageKey> = {
  FreeGrant: 'Welcome credits',
  Purchase: 'Purchase',
  Spend: 'Report',
  ReferralReward: 'Referral reward',
  Other: 'Other transaction',
}

export default function Credits() {
  useCreditsStyles()
  const { t } = useI18n()
  const cacheKey = 'credits'
  const [state, setState] = useState<PageState>(() => {
    const cached = readScreenCache<CreditsOverview>(cacheKey)
    return cached ? { status: 'ready', data: cached } : { status: 'loading' }
  })
  const [reload, setReload] = useState(0)
  const location = useLocation()
  const { payment, checkout } = returnNoticeOf(location.search)
  // Après « Actualiser le solde », le bouton disparaît avec le message : le focus passe au solde rechargé,
  // ou à « Réessayer » si le chargement échoue.
  const focusAfterRefresh = useRef(false)
  const balanceRef = useRef<HTMLDivElement>(null)
  const retryRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    let current = true
    getCredits()
      .then((data) => {
        writeScreenCache(cacheKey, data)
        if (current) setState({ status: 'ready', data })
      })
      .catch((error: unknown) => {
        deleteScreenCache(cacheKey)
        if (!current) return
        console.warn('Crédits indisponibles', error instanceof ApiError ? error.status : error)
        setState({ status: 'error' })
      })
    return () => { current = false }
  }, [reload])

  useEffect(() => {
    if (state.status === 'loading' || !focusAfterRefresh.current) return
    focusAfterRefresh.current = false
    // Seulement si le focus s'est perdu avec le bouton : ne pas reprendre un contrôle atteint pendant le chargement.
    const active = document.activeElement
    if (active && active !== document.body) return
    if (state.status === 'ready') balanceRef.current?.focus()
    else retryRef.current?.focus()
  }, [state])

  const retry = () => {
    setState({ status: 'loading' })
    setReload((value) => value + 1)
  }

  // Retour de Stripe lu une seule fois : le message quitte l'adresse (sans nouvelle entrée d'historique), comme sur Razor.
  const refreshAfterPayment = () => {
    focusAfterRefresh.current = true
    navigate(withoutPaymentReturn(location.pathname, location.search, window.location.hash), { replace: true })
    retry()
  }

  return (
    <div className="container-xxl st-credits">
      <header className="st-credits__head d-flex flex-column flex-md-row justify-content-between gap-4">
        <div>
          <h1 className="st-credits__title">{t('My credits')}</h1>
          <p className="st-credits__intro">{t('One credit gives you one premium report: PDF, recommendations and an AI summary.')}</p>
        </div>
        {state.status === 'ready' && <Balance ref={balanceRef} value={state.data.balance} />}
      </header>

      {payment && (
        <div className="st-credits__notice" role="status">
          <p className="mb-2">{t(payment)}</p>
          <button type="button" className="btn btn-st-ghost" onClick={refreshAfterPayment}>{t('Refresh balance')}</button>
        </div>
      )}
      {checkout && <p className="st-credits__notice" role="alert">{t(checkout)}</p>}

      <DelayedLoading active={state.status === 'loading'} text="Loading credits…" />
      {state.status === 'error' && (
        <div className="st-app-state st-app-state--error" role="alert">
          <p>{t('The credits could not be loaded. Check your connection, then try again.')}</p>
          <button ref={retryRef} type="button" className="btn btn-st-ghost" onClick={retry}>{t('Try again')}</button>
        </div>
      )}
      {state.status === 'ready' && <CreditContent data={state.data} />}
    </div>
  )
}

function Balance({ value, ref }: { value: number; ref: Ref<HTMLDivElement> }) {
  const { t, lang } = useI18n()
  const number = new Intl.NumberFormat(lang, { maximumFractionDigits: 0 }).format(value)
  return (
    // Groupe nommé par le libellé, le montant et l'unité : annoncé en entier quand il reçoit le focus après actualisation.
    <div ref={ref} tabIndex={-1} role="group" className="st-credits__balance"
         aria-labelledby="st-balance-label st-balance-value st-balance-unit">
      <p id="st-balance-label" className="st-credits__muted mb-1">{t('Current balance')}</p>
      <p id="st-balance-value" className="st-credits__balance-value mb-0">{number}</p>
      <p id="st-balance-unit" className="st-credits__muted mb-0">{t('credits available')}</p>
    </div>
  )
}

function CreditContent({ data }: { data: CreditsOverview }) {
  const { t, lang } = useI18n()
  const number = (value: number) => new Intl.NumberFormat(lang, { maximumFractionDigits: 0 }).format(value)
  const decimals = (value: number, digits: number) =>
    new Intl.NumberFormat(lang, { minimumFractionDigits: digits, maximumFractionDigits: digits }).format(value)
  const referralsComplete = data.referralCreditsEarned >= data.referralRewardLimit
  const referralUrl = data.referralCode
    ? `${window.location.origin}/Identity/Account/Register?referral=${encodeURIComponent(data.referralCode)}&returnUrl=${encodeURIComponent(appRoutes.dashboard)}`
    : null
  const hasReferralSection = referralUrl !== null || referralsComplete
  const [pendingPackage, setPendingPackage] = useState<number | null>(null)
  const [checkoutError, setCheckoutError] = useState<string | null>(null)
  const [copyStatus, setCopyStatus] = useState('')
  const referralInput = useRef<HTMLInputElement>(null)

  const checkout = async (packageId: number) => {
    setCheckoutError(null)
    setPendingPackage(packageId)
    try {
      const result = await createCreditCheckout(packageId)
      window.location.assign(result.url)
    } catch (error: unknown) {
      setCheckoutError(error instanceof ApiError && error.status === 404
        ? t('This offer is no longer available. Choose an available offer below.')
        : t('We could not open checkout. Please try again later.'))
      setPendingPackage(null)
    }
  }

  const copyReferralLink = async () => {
    if (!referralUrl) return
    try {
      if (!navigator.clipboard?.writeText) throw new Error('Clipboard unavailable')
      await navigator.clipboard.writeText(referralUrl)
      setCopyStatus(t('Referral link copied.'))
    } catch {
      referralInput.current?.focus()
      referralInput.current?.select()
      setCopyStatus(t('Select and copy the referral link.'))
    }
  }

  return (
    <>
      <section aria-labelledby="st-topup-title" className="st-credits__purchase">
        <h2 id="st-topup-title" className="st-credits__heading">{t('Add credits')}</h2>
        {data.packages.length === 0 ? (
          <p className="st-credits__panel st-credits__muted">{t('No credit package is available at the moment. Please check back later.')}</p>
        ) : (
          <>
            {!data.checkoutAvailable && (
              <p id="st-checkout-unavailable" className="st-credits__muted">
                {t('Purchases are temporarily unavailable. Your existing credits remain available.')}
              </p>
            )}
            {checkoutError && <p className="st-credits__notice" role="alert">{checkoutError}</p>}
            {data.packages.map((creditPackage) => (
              <div key={creditPackage.id} className="st-credits__panel st-credits__offer d-flex flex-column flex-md-row justify-content-between gap-4">
                <div>
                  <p className="st-credits__package mb-2">{t('{0} credits', number(creditPackage.credits))}</p>
                  <p className="st-credits__muted mb-0">{t('Use your credits when you generate a premium report.')}</p>
                </div>
                <form onSubmit={(event) => { event.preventDefault(); void checkout(creditPackage.id) }}>
                  {data.localCurrency && creditPackage.localPrice !== null ? (
                    <>
                      <p className="st-credits__price mb-1">
                        {t('About {0} {1}', decimals(creditPackage.localPrice, data.localCurrencyDecimals), data.localCurrency)}
                      </p>
                      <p className="st-credits__muted mb-3">{t('{0} USD', decimals(creditPackage.priceUsd, 2))}</p>
                    </>
                  ) : (
                    <p className="st-credits__price mb-3">{t('{0} USD', decimals(creditPackage.priceUsd, 2))}</p>
                  )}
                  <button type="submit" className="btn btn-st"
                          disabled={!data.checkoutAvailable || pendingPackage !== null}
                          aria-describedby={!data.checkoutAvailable ? 'st-checkout-unavailable' : undefined}>
                    {t('Buy {0} credits', number(creditPackage.credits))}
                  </button>
                  <p className="st-credits__muted st-credits__payment-note mt-2 mb-0">
                    {data.localCurrency
                      ? t('Estimated from the time zone in your profile. Stripe charges in {0} at its own exchange rate.', data.localCurrency)
                      : t('Checkout is handled by Stripe, in your local currency when available.')}
                  </p>
                </form>
              </div>
            ))}
          </>
        )}
        <p className="st-credits__muted mt-2 mb-0" role="status" aria-live="polite">
          {pendingPackage !== null ? t('Opening Stripe…') : ''}
        </p>
      </section>

      {hasReferralSection && (
        <section aria-labelledby="st-referral-title" className="st-credits__purchase">
          <h2 id="st-referral-title" className="st-credits__heading">{t('Refer a friend')}</h2>
          <div className="st-credits__panel">
            {referralUrl ? (
              <>
                <p className="st-credits__muted">
                  {t('Earn one credit when a friend signs up with your link and logs {0} different nights after signing up. You can earn up to {1} referral credits.',
                    data.referralNightsRequired, data.referralRewardLimit)}
                </p>
                <label className="form-label fw-semibold" htmlFor="st-referral-link">{t('Your referral link')}</label>
                <div className="d-flex flex-column flex-sm-row gap-2">
                  <input ref={referralInput} className="form-control" id="st-referral-link" value={referralUrl} readOnly />
                  <button className="btn btn-st-ghost flex-shrink-0" type="button" onClick={() => void copyReferralLink()}>
                    {t('Copy link')}
                  </button>
                </div>
                <p className="st-credits__muted mt-2 mb-0" role="status" aria-live="polite">{copyStatus}</p>
              </>
            ) : (
              <p className="st-credits__muted mb-0">{t('You have earned all {0} referral credits.', data.referralRewardLimit)}</p>
            )}
          </div>
        </section>
      )}

      <section aria-labelledby="st-history-title">
        <h2 id="st-history-title" className="st-credits__heading">{t('Transaction history')}</h2>
        {data.transactions.length === 0 ? (
          <div className="st-credits__panel">
            <p className="fw-semibold mb-1">{t('No transactions yet')}</p>
            <p className="st-credits__muted mb-0">{t('Your credit purchases and use will appear here.')}</p>
          </div>
        ) : (
          <div className="st-credits__panel st-credits__history" tabIndex={0} role="region" aria-labelledby="st-history-title">
            <table className="st-credits__table">
              <caption className="visually-hidden">{t('Credit transactions, newest first. Dates are shown in UTC.')}</caption>
              <thead><tr>
                <th scope="col">{t('Date (UTC)')}</th>
                <th scope="col">{t('Type')}</th>
                <th scope="col" className="st-credits__number">{t('Change')}</th>
                <th scope="col" className="st-credits__number">{t('Balance')}</th>
              </tr></thead>
              <tbody>
                {data.transactions.map((transaction) => (
                  <TransactionRow key={transaction.id} transaction={transaction} />
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </>
  )
}

function TransactionRow({ transaction }: { transaction: CreditsOverview['transactions'][number] }) {
  const { t, lang } = useI18n()
  const date = new Intl.DateTimeFormat(lang, { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })
    .format(new Date(transaction.createdAt))
  const number = (value: number) => new Intl.NumberFormat(lang, { maximumFractionDigits: 0 }).format(value)
  return (
    <tr>
      <td><time dateTime={transaction.createdAt}>{date}</time></td>
      <td>{t(typeLabels[transaction.type])}</td>
      <td className="st-credits__number">{transaction.amount > 0 ? '+' : ''}{number(transaction.amount)}</td>
      <td className="st-credits__number fw-semibold">{number(transaction.balance)}</td>
    </tr>
  )
}
