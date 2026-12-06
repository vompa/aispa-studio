import { describe, expect, it } from 'vitest'
import { fieldErrors, problemOf, problemText } from './problem'

// ADR 0113: Fehler der API sind ProblemDetails; die Hilfen ersetzen die eigenen Umwandlungen der einzelnen Seiten.
describe('problem', () => {
  it('nennt zuerst alle Feldfehler, dann detail, dann title, sonst den Ersatztext', () => {
    expect(problemText({ errors: { name: ['Der Name fehlt.'], email: ['Die E-Mail fehlt.', 'Ein @ fehlt.'] } }, 'x')).toBe(
      'Der Name fehlt. Die E-Mail fehlt. Ein @ fehlt.',
    )
    expect(problemText({ title: 'Konflikt', detail: 'Der Termin ist schon vergeben.' }, 'x')).toBe('Der Termin ist schon vergeben.')
    expect(problemText({ title: 'Konflikt', detail: null }, 'x')).toBe('Konflikt')
    expect(problemText(undefined, 'Ersatz')).toBe('Ersatz')
    expect(problemText('kein Objekt', 'Ersatz')).toBe('Ersatz')
  })

  it('liefert die Feldfehler oder ein leeres Objekt', () => {
    expect(fieldErrors({ errors: { firstName: ['Fehlt.'] } })).toEqual({ firstName: ['Fehlt.'] })
    expect(fieldErrors({ title: 'Bad Request' })).toEqual({})
    expect(fieldErrors(null)).toEqual({})
  })

  it('erkennt nur Objekte als Fehlerrumpf', () => {
    expect(problemOf({ title: 'Nicht gefunden', status: 404 })?.status).toBe(404)
    expect(problemOf(undefined)).toBeUndefined()
    expect(problemOf(404)).toBeUndefined()
  })
})
