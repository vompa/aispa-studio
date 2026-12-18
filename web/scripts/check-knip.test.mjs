import { describe, expect, it } from 'vitest'
import { compareFindings, findingKeys } from './check-knip.mjs'

const report = (...names) => ({ issues: [{ file: 'src/a.ts', exports: names.map((name) => ({ name, line: 1 })), types: [] }] })

describe('Vergleich des knip-Berichts mit der Baseline', () => {
  it('meldet nichts, wenn der Bericht der Baseline entspricht, auch nach verschobenen Zeilen', () => {
    const baseline = ['exports|src/a.ts|old']
    expect(compareFindings(baseline, findingKeys(report('old')))).toEqual({ added: [], removed: [] })
  })

  it('meldet einen Fund, der nicht in der Baseline steht', () => {
    const result = compareFindings(['exports|src/a.ts|old'], findingKeys(report('old', 'fresh')))
    expect(result.added).toEqual(['exports|src/a.ts|fresh'])
  })

  it('meldet einen Eintrag der Baseline, den knip nicht mehr findet', () => {
    const result = compareFindings(['exports|src/a.ts|old', 'exports|src/a.ts|gone'], findingKeys(report('old')))
    expect(result.removed).toEqual(['exports|src/a.ts|gone'])
  })
})
