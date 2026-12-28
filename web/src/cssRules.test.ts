import { readdirSync, readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

const css = (file: string) => readFileSync(resolve(import.meta.dirname, file), 'utf8')

/** Der Block `{ … }` der ersten Regel mit genau diesem Selektor. */
function ruleBody(source: string, selector: string): string {
  const start = source.indexOf(`\n${selector} {`)
  expect(start, `Regel ${selector} fehlt`).toBeGreaterThanOrEqual(0)
  return source.slice(start, source.indexOf('}', start))
}

describe('Regeln im CSS (Befunde B20, B32, B63)', () => {
  it('Given index.css When ein Prüftest `font-weight: 700` sucht Then gibt es keinen Treffer', () => {
    expect(css('index.css')).not.toMatch(/font-weight:\s*700/)
  })

  it('Given das Fragezeichen When gemessen Then ist die Klickfläche mindestens 24 × 24 px', () => {
    const body = ruleBody(css('index.css'), '.help-button')
    expect(Number(/(?:^|\s)width:\s*(\d+)px/.exec(body)?.[1])).toBeGreaterThanOrEqual(24)
    expect(Number(/(?:^|\s)height:\s*(\d+)px/.exec(body)?.[1])).toBeGreaterThanOrEqual(24)
  })

  it('Given der Kundenbereich im Kontrastdesign When die Zusammenfassung nur durch den Hintergrund auffällt Then hat sie einen Rand', () => {
    // Im Kontrastdesign (forced-colors) fällt der Hintergrund weg; ein durchsichtiger Rand wird dort sichtbar.
    expect(ruleBody(css('booking/booking.css'), '.summary')).toMatch(/border:\s*1px solid transparent/)
  })

  it('Given der Kundenbereich When eine Regel nur den Hintergrund --soft setzt Then setzt sie auch einen Rand', () => {
    const rules = [...css('booking/booking.css').matchAll(/([^{}]+)\{([^{}]*)\}/g)]
    const soft = rules.filter(([, , body]) => /background:\s*var\(--soft\)/.test(body))
    expect(soft.length).toBeGreaterThan(0)
    for (const [, selector, body] of soft) expect(body, selector.trim()).toMatch(/border(?:-\w+)*:\s*[^;]*\d+px/)
  })
})

describe('Dunkle Werte in index.css (Hilfe in der Windows-App, T-155)', () => {
  it('Given die Media-Query und der erzwungene Block When verglichen Then setzen beide dieselben Variablen mit denselben Werten', () => {
    const source = css('index.css')
    const declarations = (selector: string) => {
      const start = source.indexOf(`${selector} {`)
      expect(start, `Regel ${selector} fehlt`).toBeGreaterThanOrEqual(0)
      const body = source.slice(source.indexOf('{', start) + 1, source.indexOf('}', start))
      return [...body.matchAll(/(--[\w-]+):\s*([^;]+);/g)].map(([, name, value]) => `${name}: ${value}`)
    }
    const bySystem = declarations(":root:not([data-scheme='light'])")
    expect(bySystem.length).toBeGreaterThan(20)
    expect(declarations(":root[data-scheme='dark']")).toEqual(bySystem)
  })
})

describe('Mindestschriftgrößen (Auftraggeber, 29.11.2026)', () => {
  // Unter 13 px bleiben nur Pillen, Kennzeichen und Tastenkürzel-Tasten (Druck steht in @media print).
  const smallTextAllowed = new Set([
    'about/about.css .about-badge', // Kennzeichen
    'help/helpPage.css .help-role-chip', // Pille
    'help/helpPage.css .help-article ol:not(.help-crumbs ol) > li::before', // Kennzeichen
    'index.css .legend .chip', // Pille
    'index.css .status', // Pille
    'index.css .badge', // Kennzeichen
    'index.css .ai-pill', // Pille
    'index.css .sample-badge', // Kennzeichen
    'index.css .rating', // Kennzeichen
    'index.css .help-button', // Kennzeichen
  ])

  it('Given alle CSS-Dateien When font-size unter 13 px steht Then nur in der benannten Ausnahmeliste', () => {
    const files = readdirSync(import.meta.dirname, { recursive: true, encoding: 'utf8' })
      .map((file) => file.replaceAll('\\', '/'))
      .filter((file) => file.endsWith('.css'))
    expect(files.length).toBeGreaterThan(8)
    const tooSmall: string[] = []
    for (const file of files) {
      const withoutPrint = css(file).replace(/@media print\s*\{(?:[^{}]*\{[^{}]*\})*[^{}]*\}/g, '')
      for (const [, selector, body] of withoutPrint.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
        const size = /(?:^|[\s;])font-size:\s*([\d.]+)(px|rem|em)\s*;/.exec(body)
        if (!size) continue
        const px = Number(size[1]) * (size[2] === 'px' ? 1 : 16)
        const key = `${file} ${selector.trim().split('\n').pop()}`
        if (px < 13 && !smallTextAllowed.has(key)) tooSmall.push(`${key}: ${size[0].trim()}`)
      }
    }
    expect(tooSmall).toEqual([])
  })

  it('Given die Beschriftungen When --label-size gelesen wird Then sind es 14 px', () => {
    expect(css('index.css')).toMatch(/--label-size:\s*14px;/)
  })
})
