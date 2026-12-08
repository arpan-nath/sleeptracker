import { apiFetch } from './apiFetch'

export type CreditTransactionType = 'FreeGrant' | 'Purchase' | 'Spend' | 'ReferralReward' | 'Other'

export type CreditTransaction = {
  id: number
  type: CreditTransactionType
  amount: number
  balance: number
  createdAt: string
}

// localPrice : prix approximatif dans la devise du fuseau horaire du profil (taux BCE) ; Stripe facture avec son propre taux.
export type CreditPackage = { id: number; credits: number; priceUsd: number; localPrice: number | null }

export type CreditsOverview = {
  balance: number
  transactions: CreditTransaction[]
  packages: CreditPackage[]
  referralCode: string | null
  referralCreditsEarned: number
  referralRewardLimit: number
  referralNightsRequired: number
  checkoutAvailable: boolean
  // Devise (ISO 4217) déduite du fuseau horaire du profil ; null : prix en USD seulement.
  localCurrency: string | null
  localCurrencyDecimals: number
}

export type CreditCheckout = { url: string }

export function getCredits(): Promise<CreditsOverview> {
  return apiFetch<CreditsOverview>('/api/credits')
}

export function createCreditCheckout(packageId: number): Promise<CreditCheckout> {
  return apiFetch<CreditCheckout>('/api/credits/checkout', {
    method: 'POST',
    body: JSON.stringify({ packageId }),
  })
}
