type AppBridge = { invokeCSharpAction?: (message: unknown) => void }

/** Solange eine Eingabe auf die andere folgt, reicht der App eine Meldung je Sekunde. */
export const activityInterval = 1000

/**
 * Meldet Klick, Taste und Mausrad in der eingebetteten Hilfe als `{ type: 'activity' }` an die Windows-App: WebView2 verbraucht sie, die App sieht sie nicht
 * und würde sich beim Lesen sperren oder am Empfangsgerät abmelden (T-477). Gibt die Funktion zum Abmelden zurück.
 */
export function reportHelpActivity(): () => void {
  // Einmal beim Start gelesen: die Hilfe schreibt ihr Ziel später ohne „eingebettet“ in die Adresse.
  if (!new URLSearchParams(window.location.search).has('eingebettet')) return () => {}
  let last = -Infinity
  const report = () => {
    const now = performance.now()
    if (now - last < activityInterval) return
    last = now
    ;(window as unknown as AppBridge).invokeCSharpAction?.({ type: 'activity' })
  }
  const events = ['pointerdown', 'keydown', 'wheel'] as const
  for (const type of events) window.addEventListener(type, report, { capture: true, passive: true })
  return () => {
    for (const type of events) window.removeEventListener(type, report, { capture: true })
  }
}
