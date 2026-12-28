import { afterEach, describe, expect, it, vi } from 'vitest'
import { activityInterval, reportHelpActivity } from './helpActivity'

type Bridge = { invokeCSharpAction?: (message: unknown) => void }

// T-477: WebView2 verbraucht Maus und Tastatur; ohne Meldung sperrt sich die App, während jemand die Hilfe liest.
describe('Eingaben in der eingebetteten Hilfe', () => {
  const bridge = window as unknown as Bridge

  afterEach(() => {
    vi.useRealTimers()
    delete bridge.invokeCSharpAction
    window.history.replaceState({}, '', '/')
  })

  it('melden Klick, Taste und Mausrad an die App, höchstens einmal je Sekunde und nur eingebettet', () => {
    vi.useFakeTimers()
    const sent = vi.fn()
    bridge.invokeCSharpAction = sent
    const outside = reportHelpActivity()
    window.dispatchEvent(new Event('pointerdown'))
    expect(sent).not.toHaveBeenCalled()
    outside()

    window.history.replaceState({}, '', '/?eingebettet=1')
    const stop = reportHelpActivity()
    // Die Hilfe schreibt ihr Ziel später ohne „eingebettet“ in die Adresse.
    window.history.replaceState({}, '', '/?thema=kassa')
    for (const [index, type] of ['pointerdown', 'keydown', 'wheel'].entries()) {
      window.dispatchEvent(new Event(type))
      window.dispatchEvent(new Event(type))
      expect(sent).toHaveBeenCalledTimes(index + 1)
      vi.advanceTimersByTime(activityInterval)
    }
    expect(sent).toHaveBeenLastCalledWith({ type: 'activity' })

    stop()
    window.dispatchEvent(new Event('keydown'))
    expect(sent).toHaveBeenCalledTimes(3)
  })
})
