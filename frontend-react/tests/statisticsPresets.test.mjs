import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import ts from 'typescript'
const source = await readFile(new URL('../src/admin/statisticsPresets.ts', import.meta.url), 'utf8')
const { outputText } = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.ESNext } })
const { statisticsPresets } = await import(`data:text/javascript;base64,${Buffer.from(outputText).toString('base64')}`)

test('les périodes incluent aujourd’hui et traversent correctement le changement d’année', () => {
  const presets = statisticsPresets(new Date('2026-01-02T12:00:00Z'))
  assert.deepEqual(presets.map(p => [p.from, p.to]), [
    ['2026-01-02', '2026-01-02'], ['2025-12-27', '2026-01-02'],
    ['2025-12-04', '2026-01-02'], ['2026-01-01', '2026-01-02'],
  ])
})
test('les bornes suivent UTC et comprennent le 29 février', () => {
  const presets = statisticsPresets(new Date('2024-02-29T23:30:00-05:00'))
  assert.equal(presets[0].from, '2024-03-01')
  assert.equal(presets[1].from, '2024-02-24')
  assert.equal(presets[2].from, '2024-02-01')
})
