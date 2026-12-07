// Exécute l'entrée animée des écrans (src/glass/useScreenEntrance.ts) sans navigateur : React, anime.js et le DOM sont
// remplacés par de petites doublures, pour vérifier ce que l'animation pose sur les éléments (issue #100).
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import { runInNewContext } from 'node:vm'
import ts from 'typescript'

const source = await readFile(new URL('../src/glass/useScreenEntrance.ts', import.meta.url), 'utf8')
const { outputText } = ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
})

// --- DOM minimal : balises, classes, attributs, descendants ---------------------------------------------------------
function matchesSimple(el, selector) {
  const parts = selector.match(/^([a-z0-9]*)((?:\.[\w-]+|\[[\w-]+\])*)$/i)
  if (!parts) throw new Error(`Sélecteur non géré : ${selector}`)
  const [, tag, rest] = parts
  if (tag && el.tag !== tag) return false
  for (const token of rest.match(/\.[\w-]+|\[[\w-]+\]/g) ?? []) {
    if (token.startsWith('.') && !el.classes.includes(token.slice(1))) return false
    if (token.startsWith('[') && !(token.slice(1, -1) in el.attrs)) return false
  }
  return true
}
function matches(el, selector) {
  return selector.split(',').some((alternative) => {
    const chain = alternative.trim().split(/\s+/)
    if (!matchesSimple(el, chain.at(-1))) return false
    let node = el.parent
    for (let i = chain.length - 2; i >= 0; i--) {
      while (node && !matchesSimple(node, chain[i])) node = node.parent
      if (!node) return false
      node = node.parent
    }
    return true
  })
}
class Text {
  constructor(text) { this.nodeType = 3; this.textContent = text }
}
class El {
  constructor(tag, { className = '', attrs = {} } = {}, ...children) {
    this.nodeType = 1
    this.tag = tag
    this.classes = className.split(' ').filter(Boolean)
    this.attrs = attrs
    this.nodes = []
    this.parent = null
    const values = new Map()
    this.style = {
      values,
      setProperty: (name, value) => values.set(name, value),
      removeProperty: (name) => values.delete(name),
    }
    for (const child of children) this.append(child)
  }
  append(child) {
    const node = typeof child === 'string' ? new Text(child) : child
    if (node instanceof El) node.parent = this
    this.nodes.push(node)
  }
  replaceChildren(...children) {
    this.nodes = []
    for (const child of children) this.append(child)
  }
  get children() { return this.nodes.filter((n) => n instanceof El) }
  get firstChild() { return this.nodes[0] ?? null }
  get textContent() { return this.nodes.map((n) => n.textContent).join('') }
  descendants() { return this.children.flatMap((c) => [c, ...c.descendants()]) }
  querySelectorAll(selector) { return this.descendants().filter((el) => matches(el, selector)) }
  querySelector(selector) { return this.querySelectorAll(selector)[0] ?? null }
  closest(selector) {
    for (let node = this; node; node = node.parent) if (matches(node, selector)) return node
    return null
  }
}
const h = (tag, props, ...children) => new El(tag, props, ...children)

/** Écran type : en-tête avec <h1>, puis une carte avec un score. */
const screen = () => h('div', { className: 'container-xxl' },
  h('header', {}, h('h1', {}, 'Mon tableau de bord')),
  h('section', { className: 'st-card' }, h('h2', {}, 'Score'), h('p', { className: 'st-kpi__value' }, '82')))

// --- Environnement : anime.js, React, minuteries, préférence de mouvement --------------------------------------------
function setup({ reducedMotion = false, animeMissing = false } = {}) {
  const calls = []
  const observers = []
  const warnings = []
  const styleOf = (el) => el.style ?? { setProperty() {} }
  let broken = false
  const animate = (targets, params) => {
    if (animeMissing || broken) throw new TypeError('animate is not a function')
    calls.push({ targets, params })
    return { cancel() {} }
  }
  const utils = {
    set: (targets, props) => {
      if (animeMissing) throw new TypeError('utils is undefined')
      for (const el of [targets].flat()) for (const [k, v] of Object.entries(props)) styleOf(el).setProperty(k, String(v))
    },
  }
  let cleanup = () => {}
  const react = { useLayoutEffect: (effect) => { cleanup = effect() ?? (() => {}) } }
  class MutationObserver {
    constructor(callback) { this.callback = callback; this.active = false; observers.push(this) }
    observe() { this.active = true }
    disconnect() { this.active = false }
  }
  const module = { exports: {} }
  runInNewContext(outputText, {
    module, exports: module.exports,
    require: (name) => {
      if (name === 'animejs') return { animate, utils }
      if (name === 'react') return react
      if (name === '../forms/formUtils') return { prefersReducedMotion: () => reducedMotion }
      throw new Error(`Module inattendu : ${name}`)
    },
    MutationObserver,
    Node: { TEXT_NODE: 3 },
    window: { setTimeout: () => 0, clearTimeout() {} },
    console: { warn: (...args) => warnings.push(args) },
  })
  const run = (root) => module.exports.useScreenEntrance({ current: root }, 'dashboard', true)
  // Le navigateur signale un ajout dans <main> : l'observateur relance la recherche du titre et des cartes
  const mutate = () => { for (const o of observers) if (o.active) o.callback([]) }
  return { calls, warnings, run, mutate, unmount: () => cleanup(), breakAnimate: () => { broken = true } }
}

const blurOf = (value) => Number(/blur\((\d+(?:\.\d+)?)px\)/.exec(value ?? '')?.[1] ?? 0)
const leftovers = (root) => [root, ...root.descendants()].filter((el) => el.style.values.size)

test('mouvement réduit : aucune animation et aucun style posé', () => {
  const env = setup({ reducedMotion: true })
  const root = h('main', {}, screen())
  env.run(root)
  env.mutate()
  assert.equal(env.calls.length, 0)
  assert.deepEqual(leftovers(root), [])
})

test('anime.js indisponible : le contenu reste visible, sans opacité ni flou résiduel', () => {
  const env = setup({ animeMissing: true })
  const root = h('main', {}, screen())
  env.run(root)
  assert.deepEqual(leftovers(root).map((el) => [el.tag, [...el.style.values]]), [])
  assert.equal(root.querySelector('.st-kpi__value').textContent, '82')
  assert.equal(env.warnings.length, 1)
})

test('écran quitté en pleine animation : tout revient à son état final', () => {
  const env = setup()
  const root = h('main', {}, screen())
  env.run(root)
  assert.ok(env.calls.length > 0)
  env.unmount()
  assert.deepEqual(leftovers(root), [])
  assert.equal(root.querySelector('.st-kpi__value').textContent, '82')
})

test('chargement rapide : le vrai titre de l\'écran reçoit l\'animation d\'entrée', () => {
  const env = setup()
  // « Chargement… » ne s'affiche qu'après un délai (ScreenLoading) : <main> est d'abord vide
  const root = h('main', {})
  env.run(root)
  assert.equal(env.calls.length, 0)
  const real = screen()
  root.replaceChildren(real)
  env.mutate()
  const targets = env.calls.flatMap((c) => [c.targets].flat())
  assert.ok(targets.includes(real.querySelector('header')), 'le vrai titre est animé')
  assert.ok(targets.includes(real.querySelector('.st-card')), 'les cartes sont animées')
})

test('animate() en erreur après la mise en place : rien ne reste transparent', () => {
  const env = setup()
  const root = h('main', {}, screen())
  // utils.set fonctionne, animate échoue (version d'anime.js incompatible, par exemple)
  env.breakAnimate()
  env.run(root)
  assert.deepEqual(leftovers(root).map((el) => [el.tag, [...el.style.values]]), [])
  assert.equal(env.warnings.length, 1)
})

test('entrée douce : durées ≤ 400 ms, flou léger sur le titre seulement, sans rebond', () => {
  const env = setup()
  const cards = Array.from({ length: 12 }, () => h('section', { className: 'st-card' }, h('h2', {}, 'Carte'), h('p', {}, 'Texte')))
  const root = h('main', {}, h('header', {}, h('h1', {}, 'Titre')), ...cards)
  env.run(root)
  assert.ok(env.calls.length > 0)
  for (const { targets, params } of env.calls) {
    assert.ok(params.duration <= 400, `durée ${params.duration} ms`)
    assert.ok((params.delay ?? 0) + params.duration <= 800, `entrée finie en 800 ms au plus (${params.delay} + ${params.duration})`)
    assert.doesNotMatch(String(params.ease), /elastic|bounce|back|spring/i)
    if (!params.filter) continue
    // Un seul élément flouté (le titre) : flouter le contenu de chaque carte coûte cher et paraît saccadé
    assert.deepEqual([targets].flat().map((el) => el.tag), ['header'])
    assert.ok(blurOf(params.filter[0]) <= 6, `flou de départ ${params.filter[0]}`)
  }
})
