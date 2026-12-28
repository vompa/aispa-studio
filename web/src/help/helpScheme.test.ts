import { afterEach, describe, expect, it } from 'vitest'
import { installHelpScheme } from './helpScheme'

afterEach(() => {
  delete document.documentElement.dataset.scheme
  window.history.replaceState(null, '', '/')
})

describe('Farbschema der Hilfe in der Windows-App (T-155)', () => {
  it('Given ?schema=dunkel When die Seite startet Then steht data-scheme=dark am Wurzelelement; ein unbekannter Wert setzt nichts', () => {
    window.history.replaceState(null, '', '/?schema=dunkel')
    installHelpScheme()
    expect(document.documentElement.dataset.scheme).toBe('dark')

    delete document.documentElement.dataset.scheme
    window.history.replaceState(null, '', '/?schema=violett')
    installHelpScheme()
    expect(document.documentElement.dataset.scheme).toBeUndefined()
  })

  it('Given die laufende Seite When die App aispaHelpScheme aufruft Then wechselt das Attribut und die Adresse behält Thema und Schema', () => {
    window.history.replaceState(null, '', '/?thema=kassa&schema=dunkel')
    installHelpScheme()

    window.aispaHelpScheme?.('hell')
    expect(document.documentElement.dataset.scheme).toBe('light')
    expect(window.location.search).toBe('?thema=kassa&schema=hell')

    window.aispaHelpScheme?.('')
    expect(document.documentElement.dataset.scheme).toBeUndefined()
    expect(window.location.search).toBe('?thema=kassa')
  })
})
