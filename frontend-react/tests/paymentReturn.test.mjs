import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import ts from 'typescript'
const source = await readFile(new URL('../src/credits/paymentReturn.ts', import.meta.url), 'utf8')
const { outputText } = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.ESNext } })
const { returnNoticeOf, withoutPaymentReturn } = await import(`data:text/javascript;base64,${Buffer.from(outputText).toString('base64')}`)

test('le retour de Stripe affiche le message de paiement ou d’abandon', () => {
  assert.match(returnNoticeOf('?payment=returned').payment, /^Back from Stripe/)
  assert.match(returnNoticeOf('?payment=canceled').payment, /^You are back from checkout/)
  assert.equal(returnNoticeOf('').payment, null)
  assert.equal(returnNoticeOf('?payment=autre').payment, null)
})

test('actualiser le solde retire seulement le retour de Stripe de l’adresse', () => {
  assert.equal(withoutPaymentReturn('/app/credits', '?payment=returned'), '/app/credits')
  assert.equal(withoutPaymentReturn('/app/credits', '?payment=canceled'), '/app/credits')
  assert.equal(withoutPaymentReturn('/app/credits', '?lang=es&payment=returned', '#historique'), '/app/credits?lang=es#historique')
})

test('une adresse sans retour de Stripe n’affiche plus le message', () => {
  const after = withoutPaymentReturn('/app/credits', '?payment=returned')
  assert.equal(returnNoticeOf(new URL(after, 'http://localhost').search).payment, null)
})
