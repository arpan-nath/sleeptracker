// src/credits/paymentReturn.ts — messages de retour de Stripe Checkout (?payment=…) et d'échec d'ouverture
// (?checkout=…) sur la page des crédits. Le message de retour ne sert qu'une fois : « Actualiser le solde » le retire
// de l'adresse, comme le lien du même nom côté Razor (/Credits sans paramètre).
import type { MessageKey } from '../i18n/messages'

export type ReturnNotice = { payment: MessageKey | null; checkout: MessageKey | null }

export function returnNoticeOf(search: string): ReturnNotice {
  const query = new URLSearchParams(search)
  const payment = query.get('payment')
  const checkout = query.get('checkout')
  return {
    payment: payment === 'returned'
      ? 'Back from Stripe. Your credits will appear once your payment is confirmed. Refresh your balance if needed.'
      : payment === 'canceled'
        ? 'You are back from checkout. Check your balance and transaction history before starting another purchase.'
        : null,
    checkout: checkout === 'package'
      ? 'This offer is no longer available. Choose an available offer below.'
      : checkout === 'unavailable'
        ? 'We could not open checkout. Please try again later.'
        : null,
  }
}

/** Adresse sans le paramètre « payment » ; les autres paramètres et le fragment sont conservés. */
export function withoutPaymentReturn(pathname: string, search: string, hash = ''): string {
  const query = new URLSearchParams(search)
  query.delete('payment')
  const rest = query.toString()
  return `${pathname}${rest ? `?${rest}` : ''}${hash}`
}
