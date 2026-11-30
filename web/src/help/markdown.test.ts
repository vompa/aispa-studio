import { describe, expect, it } from 'vitest'
import { parseMarkdown } from './markdown'

describe('Hinweiskästen im Leser', () => {
  it('liest „> Hinweis:“, „> Tipp:“ und „> Achtung:“ als Kästen und führt Fortsetzungszeilen zusammen', () => {
    const blocks = parseMarkdown('Text.\n\n> Hinweis: Eins\n> zwei\n\n> Tipp: Drei\n\n> Achtung: Vier **fett**\n')
    expect(blocks.map((b) => b.kind)).toEqual(['paragraph', 'callout', 'callout', 'callout'])
    const callouts = blocks.flatMap((b) => (b.kind === 'callout' ? [b] : []))
    expect(callouts.map((b) => b.type)).toEqual(['hint', 'tip', 'warning'])
    expect(callouts[0].spans.map((s) => s.text).join('')).toBe('Eins zwei')
    expect(callouts[2].spans.some((s) => s.bold)).toBe(true)
  })

  it('lässt ein Zitat ohne Stichwort ein Absatz bleiben', () => {
    expect(parseMarkdown('> Irgendein Zitat\n').map((b) => b.kind)).toEqual(['paragraph'])
  })
})

describe('Tabellen im Leser', () => {
  it('liest Kopfzeile und Zeilen, überspringt die Trennzeile und lässt Text davor und danach Absatz bleiben', () => {
    const blocks = parseMarkdown('Vorher.\n\n| Name | Wert |\n| --- | --- |\n| **Eins** | 1 |\n| Zwei | `2` |\nNachher.\n')
    expect(blocks.map((b) => b.kind)).toEqual(['paragraph', 'table', 'paragraph'])
    const table = blocks[1]
    if (table.kind !== 'table') throw new Error('keine Tabelle')
    expect(table.header.map((c) => c[0].text)).toEqual(['Name', 'Wert'])
    expect(table.rows).toHaveLength(2)
    expect(table.rows[0][0][0]).toEqual({ text: 'Eins', bold: true })
    expect(table.rows[1][1][0]).toEqual({ text: '2', code: true })
  })
})
