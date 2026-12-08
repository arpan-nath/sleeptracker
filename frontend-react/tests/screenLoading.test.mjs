// Exécute l'écran « Chargement… » des écrans chargés à la demande (src/ScreenLoadError.tsx) avec un mini-rendu React
// simulé (useState, useEffect) : un chargement rapide ne doit rien faire clignoter (issue #100).
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import { runInNewContext } from 'node:vm'
import ts from 'typescript'

const source = await readFile(new URL('../src/ScreenLoadError.tsx', import.meta.url), 'utf8')
const { outputText } = ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.React },
})

/** Monte ScreenLoading une fois, avec des minuteries manuelles ; renvoie l'arbre rendu et de quoi faire avancer le temps. */
function mount() {
  const timers = new Map()
  let now = 0
  let nextTimer = 1
  const status = { textContent: '' }
  const hooks = { states: [], effects: [], index: 0 }
  let rendered = null
  let ScreenLoading

  const react = {
    Component: class {},
    createElement: (type, props, ...children) => ({ type, props: props ?? {}, children: children.flat() }),
    useState: (initial) => {
      const i = hooks.index++
      if (!(i in hooks.states)) hooks.states[i] = typeof initial === 'function' ? initial() : initial
      return [hooks.states[i], (value) => { hooks.states[i] = typeof value === 'function' ? value(hooks.states[i]) : value; render() }]
    },
    useEffect: (effect, deps) => {
      const i = hooks.index++
      const previous = hooks.effects[i]
      if (previous && deps && previous.deps && deps.every((d, k) => Object.is(d, previous.deps[k]))) return
      previous?.cleanup?.()
      hooks.effects[i] = { deps, cleanup: undefined, pending: effect }
    },
  }
  const render = () => {
    hooks.index = 0
    rendered = ScreenLoading({ heading: 'My dashboard' })
    for (const e of hooks.effects) if (e?.pending) { e.cleanup = e.pending() ?? undefined; e.pending = undefined }
  }
  const module = { exports: {} }
  runInNewContext(outputText, {
    module, exports: module.exports, console, React: react,
    require: (name) => {
      if (name === 'react') return react
      if (name === './i18n/context') return { useI18n: () => ({ t: (key) => ({ 'Loading…': 'Chargement…', 'My dashboard': 'Mon tableau de bord' })[key] ?? key }) }
      throw new Error(`Module inattendu : ${name}`)
    },
    document: { getElementById: (id) => (id === module.exports.appStatusId ? status : null) },
    window: {
      setTimeout: (callback, delay) => { const id = nextTimer++; timers.set(id, { at: now + delay, callback }); return id },
      clearTimeout: (id) => timers.delete(id),
    },
  })
  ScreenLoading = module.exports.ScreenLoading
  render()
  return {
    status,
    tree: () => rendered,
    texts: () => collect(rendered),
    advance: (ms) => {
      now += ms
      for (const [id, timer] of [...timers]) if (timer.at <= now) { timers.delete(id); timer.callback() }
    },
    unmount: () => { for (const e of hooks.effects) e?.cleanup?.() },
    pendingTimers: () => timers.size,
  }
}
const collect = (node) => (node == null || typeof node === 'boolean' ? [] : typeof node === 'string' ? [node]
  : node.children.flatMap(collect))
const types = (node) => (node && typeof node === 'object' ? [node.type, ...node.children.flatMap(types)] : [])

test('chargement rapide : rien n\'est affiché ni annoncé pendant les premières 200 ms', () => {
  const screen = mount()
  assert.deepEqual(screen.texts(), [])
  assert.ok(!types(screen.tree()).includes('h1'), 'pas de titre provisoire qui serait aussitôt remplacé')
  assert.equal(screen.status.textContent, '')
  screen.advance(199)
  assert.deepEqual(screen.texts(), [])
  screen.unmount() // l'écran réel arrive : la minuterie est annulée, rien ne s'affiche plus tard
  assert.equal(screen.pendingTimers(), 0)
  assert.equal(screen.status.textContent, '')
})

test('chargement lent : titre et « Chargement… » apparaissent après le délai, puis sont annoncés', () => {
  const screen = mount()
  screen.advance(200)
  assert.deepEqual(screen.texts(), ['Mon tableau de bord', 'Chargement…'])
  assert.ok(types(screen.tree()).includes('h1'), 'un seul <h1>, celui de l\'écran attendu')
  assert.equal(screen.status.textContent, 'Chargement…')
  screen.unmount()
  assert.equal(screen.status.textContent, '')
})
