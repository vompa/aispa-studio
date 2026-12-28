import { describe, expect, it } from 'vitest'
import { amount, parseAmount } from './format'

// T-505: „1.250“ las „Mein Tag“ still als 1,25.
describe('parseAmount', () => {
  it('liest in österreichischer Schreibweise und rät nie', () => {
    const cases: [string, number | null][] = [
      ['1.250', 1250],
      ['1.250,5', 1250.5],
      ['1 250', 1250],
      ['1\u00a0250', 1250],
      ['1,25', 1.25],
      ['1.25', 1.25],
      ['12.50', 12.5],
      ['1,250', 1.25],
      ['0.125', 0.125],
      ['01.250', null],
      ['1250.000', null],
      ['1.25,5', null],
      ['12 50', null],
      ['1,2345', null],
      ['-5', null],
      ['', null],
    ]
    expect(cases.map(([text]) => [text, parseAmount(text)])).toEqual(cases)
    for (const value of [0, 0.125, 1.125, 12.5, 1250, 1234.567, 999999]) expect(parseAmount(amount(value))).toBe(value)
  })
})
