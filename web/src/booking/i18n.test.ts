import { afterEach, describe, expect, it, vi } from 'vitest'
import { detectLanguage, sameClock } from './i18n'

function browserLanguage(value: string | undefined) {
  vi.spyOn(window.navigator, 'language', 'get').mockReturnValue(value as string)
}

describe('detectLanguage', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    window.location.hash = ''
    localStorage.clear()
  })

  it('nimmt eine bekannte Browsersprache', () => {
    browserLanguage('fr-CH')
    expect(detectLanguage()).toBe('fr')
  })

  it('fällt bei unbekannter Browsersprache auf Deutsch zurück', () => {
    browserLanguage('es-ES')
    expect(detectLanguage()).toBe('de')
  })

  it('fällt ohne Browsersprache auf Deutsch zurück', () => {
    browserLanguage(undefined)
    expect(detectLanguage()).toBe('de')
  })

  it('lässt die Sprache aus dem Link vorgehen', () => {
    browserLanguage('es-ES')
    window.location.hash = '#/buchen?lang=it'
    expect(detectLanguage()).toBe('it')
  })
})

describe('sameClock', () => {
  it('vergleicht die Uhrzeit, nicht den Namen der Zeitzone', () => {
    const winter = '2027-03-01T09:00:00Z'
    expect(sameClock(winter, 'Europe/Vienna', 'Europe/Berlin')).toBe(true)
    expect(sameClock(winter, 'Europe/Vienna', 'Europe/London')).toBe(false)
    // Tunis hat im Winter dieselbe Uhrzeit wie Wien, im Sommer nicht.
    expect(sameClock(winter, 'Europe/Vienna', 'Africa/Tunis')).toBe(true)
    expect(sameClock('2027-07-01T09:00:00Z', 'Europe/Vienna', 'Africa/Tunis')).toBe(false)
  })
})
