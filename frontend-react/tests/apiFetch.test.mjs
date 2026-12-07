// Exécute le module de production sans navigateur ; aucun serveur ni secret nécessaire.
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import ts from 'typescript'

const source = await readFile(new URL('../src/api/apiFetch.ts', import.meta.url), 'utf8')
const { outputText } = ts.transpileModule(source.replace('import.meta.env.BASE_URL', JSON.stringify('/app/')), {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
})
const apiUrl = `data:text/javascript;base64,${Buffer.from(outputText).toString('base64')}`
const api = await import(apiUrl)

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


test('synthèse, restauration et PDF demandent explicitement la nouvelle langue', async (t) => {
  async function load(name, imports) {
    const source = await readFile(new URL(`../src/api/${name}.ts`, import.meta.url), 'utf8')
    let { outputText } = ts.transpileModule(source, {
      compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
    })
    for (const [path, url] of Object.entries(imports)) outputText = outputText.replaceAll(`'${path}'`, JSON.stringify(url))
    return `data:text/javascript;base64,${Buffer.from(outputText).toString('base64')}`
  }
  const adminUrl = await load('admin', { './apiFetch': apiUrl })
  const summary = await import(await load('adminSummary', { './apiFetch': apiUrl, './admin': adminUrl }))
  const previous = globalThis.document
  globalThis.document = { documentElement: { lang: 'fr' } }
  t.after(() => { globalThis.document = previous })
  const calls = []
  t.mock.method(globalThis, 'fetch', async (url, init) => {
    calls.push({ url, lang: init.headers.get('Accept-Language') })
    assert.equal(init.credentials, 'omit')
    if (init.method === 'POST') {
      const body = JSON.parse(init.body)
      assert.equal(typeof body.period, 'number')
      assert.equal(typeof body.comparisonMode, 'number')
    }
    return new Response('{}', { headers: { 'Content-Type': 'application/json' } })
  })
  const selection = { from: '2026-12-01', to: '2026-12-06', period: 'Day', comparisonMode: 'Previous', referenceFrom: '', referenceTo: '' }
  for (const lang of ['fr', 'en', 'es']) {
    await summary.getLatestSummary(selection, lang)
    await summary.generateSummary(selection, lang)
    await summary.getSummaryPdf('2026-12-06T12:00:00Z', lang)
    await summary.getSummaryPdf('2026-12-06T12:00:00Z', lang, true)
    assert.deepEqual(calls.slice(-4).map(c => c.lang), [lang, lang, lang, lang])
    assert.ok(calls.at(-1).url.includes('download=true'))
    assert.ok(!calls.at(-2).url.includes('download=true'))
  }
})

test('seul le changement de mot de passe joint le cookie de session, toujours avec le jeton', async (t) => {
  const source = await readFile(new URL('../src/api/accountSettings.ts', import.meta.url), 'utf8')
  const { outputText } = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
  })
  const account = await import(`data:text/javascript;base64,${Buffer.from(outputText.replaceAll("'./apiFetch'", JSON.stringify(apiUrl))).toString('base64')}`)
  const previous = globalThis.document
  globalThis.document = { documentElement: { lang: 'fr' } }
  t.after(() => { globalThis.document = previous })
  api.setAccessTokenProvider(() => 'jeton-de-test')
  const calls = []
  t.mock.method(globalThis, 'fetch', async (url, init) => {
    calls.push({ url, method: init.method ?? 'GET', credentials: init.credentials })
    assert.equal(init.headers.get('Authorization'), 'Bearer jeton-de-test')
    return url.endsWith('/password') && init.method === 'PUT'
      ? new Response(null, { status: 204 })
      : new Response('{}', { headers: { 'Content-Type': 'application/json' } })
  })

  await account.getPasswordState()
  assert.equal(await account.changePassword({ currentPassword: 'a', newPassword: 'b', confirmPassword: 'b' }), undefined)
  await account.deleteAccount('a', true)

  assert.deepEqual(calls.map(c => `${c.method} ${c.url} ${c.credentials}`), [
    'GET /api/account/password omit',
    'PUT /api/account/password same-origin',
    'POST /api/account/deletion omit',
  ])
})
