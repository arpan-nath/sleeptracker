// Exécute le démarrage de production avec des frontières React/OIDC simulées, sans navigateur ni connexion réelle.
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import { runInNewContext } from 'node:vm'
import ts from 'typescript'

const source = await readFile(new URL('../src/main.tsx', import.meta.url), 'utf8')
const { outputText } = ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.React },
})
const executable = outputText.replace(/^import .*;$/gm, '').replace(/^export \{\};$/gm, '')

async function start(path, session = false) {
  const result = { path, signIn: 0, protected: 0, public: false }
  const location = { pathname: path }
  runInNewContext(executable, {
    console,
    window: { location, history: { replaceState: (_state, _title, next) => { result.path = next; location.pathname = next } } },
    document: { getElementById: () => ({}) },
    React: { createElement: (component, props, ...children) => ({ component, props, children }) },
    StrictMode: 'strict', I18nProvider: 'language', App: 'app', SignInError: 'error',
    createRoot: () => ({ render: tree => { result.public = !!tree.children[0].children[0].props?.publicMode } }),
    appRoutes: { dashboard: '/app/', home: '/app/home', privacy: '/app/privacy', equipment: '/app/equipment', articles: '/app/articles' },
    articleSlugOf: () => null,
    screenOf: () => 'dashboard',
    userManager: { getUser: async () => null },
    signIn: async () => { result.signIn++ },
    ensureSignedIn: async () => { result.protected++; return false },
    fetch: async () => ({ ok: true, json: async () => ({ signedIn: session }) }),
  })
  await new Promise(resolve => setImmediate(resolve))
  return result
}

test('entrée sans session : accueil public React sans redirection Identity', async () => {
  const result = await start('/app/')
  assert.equal(result.path, '/app/home')
  assert.equal(result.public, true)
  assert.equal(result.signIn, 0)
  assert.equal(result.protected, 0)
})
test('entrée avec session : reprise OIDC du tableau de bord', async () => {
  assert.equal((await start('/app/', true)).signIn, 1)
})
test('accès explicite à une page membre : connexion toujours requise', async () => {
  assert.equal((await start('/app/tracking')).protected, 1)
})
test('accueil après déconnexion : reste public', async () => {
  const result = await start('/app/home')
  assert.equal(result.public, true)
  assert.equal(result.signIn, 0)
})
