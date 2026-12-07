import { apiFetch } from './apiFetch'

export type CreditTransactionType = 'FreeGrant' | 'Purchase' | 'Spend' | 'ReferralReward' | 'Other'

export type CreditTransaction = {
  id: number
  type: CreditTransactionType
  amount: number
  balance: number
  createdAt: string
}

export type CreditPackage = { id: number; credits: number; priceUsd: number }

export type CreditsOverview = {
  balance: number
  transactions: CreditTransaction[]
  packages: CreditPackage[]
  referralCode: string | null
  referralCreditsEarned: number
  referralRewardLimit: number
  referralNightsRequired: number
  checkoutAvailable: boolean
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
