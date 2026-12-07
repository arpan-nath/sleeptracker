// Exécute src/glass/useChartAnimation.ts sans navigateur : un graphique s'anime à l'arrivée de ses données, pas quand
// il est redessiné pour la langue ou le thème (issue #100).
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import { runInNewContext } from 'node:vm'
import ts from 'typescript'

const source = await readFile(new URL('../src/glass/useChartAnimation.ts', import.meta.url), 'utf8')
const { outputText } = ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
})

/** Un composant avec son useRef : renvoie le hook, appelé à chaque rendu comme dans Dashboard ou ReportChart. */
function component({ reducedMotion = false } = {}) {
  const ref = { current: undefined }
  const module = { exports: {} }
  runInNewContext(outputText, {
    module, exports: module.exports,
    require: (name) => {
      if (name === 'react') return { useRef: (initial) => { if (!('set' in ref)) { ref.current = initial; ref.set = true } return ref } }
      if (name === '../forms/formUtils') return { prefersReducedMotion: () => reducedMotion }
      throw new Error(`Module inattendu : ${name}`)
    },
  })
  return (data) => module.exports.useChartAnimation(data)
}

test('premier dessin des données : animation courte (≤ 400 ms)', () => {
  const render = component()
  const animation = render(['nuit 1'])()
  assert.ok(animation && animation.duration <= 400)
})

test('redessin des mêmes données (langue, thème) après l\'animation : rien ne rejoue', () => {
  const render = component()
  const data = ['nuit 1']
  const first = render(data)()
  first.onComplete()
  assert.equal(render(data)(), false)
})

test('redessin avant la fin de l\'animation (double effet du mode strict) : l\'animation repart', () => {
  const render = component()
  const data = ['nuit 1']
  render(data)()
  assert.ok(render(data)())
})

test('mêmes nuits relues auprès du serveur (nouvel objet, changement de langue) : rien ne rejoue', () => {
  const render = component()
  render([{ date: '2026-12-01', score: 82 }])().onComplete()
  assert.equal(render([{ date: '2026-12-01', score: 82 }])(), false)
})

test('nouvelles données : le graphique s\'anime de nouveau', () => {
  const render = component()
  render(['nuit 1'])().onComplete()
  assert.ok(render(['nuit 1', 'nuit 2'])())
})

test('mouvement réduit : jamais d\'animation', () => {
  const render = component({ reducedMotion: true })
  assert.equal(render(['nuit 1'])(), false)
})
