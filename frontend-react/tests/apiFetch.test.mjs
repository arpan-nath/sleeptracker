// Exécute le module de production sans navigateur ; aucun serveur ni secret nécessaire.
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import ts from 'typescript'

const source = await readFile(new URL('../src/api/apiFetch.ts', import.meta.url), 'utf8')
const { outputText } = ts.transpileModule(source.replace('import.meta.env.BASE_URL', JSON.stringify('/app/')), {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
})
const api = await import(`data:text/javascript;base64,${Buffer.from(outputText).toString('base64')}`)

test('JSON, écritures et PDF utilisent le JWT et la langue React sans cookie Razor', async (t) => {
  t.mock.method(globalThis, 'fetch', async (_url, init) => {
    assert.equal(init.credentials, 'omit')
    assert.equal(init.headers.get('Authorization'), 'Bearer jeton-de-test')
    assert.equal(init.headers.get('Accept-Language'), 'es')
    return new Response(JSON.stringify({ ok: true }), { headers: { 'Content-Type': 'application/json' } })
  })
  const previous = globalThis.document
  globalThis.document = { documentElement: { lang: 'es' }, cookie: '.AspNetCore.Culture=c=fr|uic=fr' }
  t.after(() => { globalThis.document = previous })
  api.setAccessTokenProvider(() => 'jeton-de-test')
  assert.deepEqual(await api.apiFetch('/api/admin/users'), { ok: true })
  await api.apiFetch('/api/admin/summary', { method: 'POST', body: '{}', credentials: 'include' })
  assert.ok(await api.apiBlobFetch('/api/admin/summary/pdf') instanceof Blob)
})

test('une langue explicite reste prioritaire et les erreurs localisées sont conservées', async (t) => {
  const previous = globalThis.document
  globalThis.document = { documentElement: { lang: 'fr' } }
  t.after(() => { globalThis.document = previous })
  t.mock.method(globalThis, 'fetch', async (_url, init) => {
    assert.equal(init.headers.get('Accept-Language'), 'en')
    assert.equal(init.credentials, 'omit')
    return new Response(JSON.stringify({ errors: { email: ['Enter an email address.'] } }), {
      status: 422, headers: { 'Content-Type': 'application/problem+json' },
    })
  })
  await assert.rejects(api.apiFetch('/api/admin/users', { headers: { 'Accept-Language': 'en' } }), error => {
    assert.equal(error.status, 422)
    assert.deepEqual(error.fieldErrors.email, ['Enter an email address.'])
    return true
  })
})
