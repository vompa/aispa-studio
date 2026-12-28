// Mengen der Inventur, die noch nicht beim Server sind (kein Netz im Lagerraum). Sie liegen im Speicher des Browsers,
// bis sie gesendet sind, und nur für die laufende Zählung. Abmelden löscht sie (offline.ts). Die Zeit der Eingabe steht dabei:
// Buchungen nach dem Zählen bleiben beim Abschluss erhalten, dafür muss der Server wissen, wann gezählt wurde.

const PREFIX = 'aispa-mein-tag-count:'

/** Text des Zählfelds und wann er eingegeben wurde (Uhr dieses Geräts); ohne Zeit aus einer älteren Fassung der Seite. */
type PendingCount = { text: string; at?: number }
type Pending = Record<string, PendingCount>

function read(sessionId: string): Pending {
  try {
    const parsed: unknown = JSON.parse(localStorage.getItem(PREFIX + sessionId) ?? '{}')
    if (!parsed || typeof parsed !== 'object') return {}
    return Object.fromEntries(
      Object.entries(parsed as Record<string, string | PendingCount>).map(([id, v]) => [id, typeof v === 'string' ? { text: v } : v]),
    )
  } catch {
    return {}
  }
}

function write(sessionId: string, pending: Pending) {
  try {
    if (Object.keys(pending).length === 0) localStorage.removeItem(PREFIX + sessionId)
    else localStorage.setItem(PREFIX + sessionId, JSON.stringify(pending))
  } catch {
    // Speicher voll oder gesperrt: Die Zeile bleibt in der Maske stehen und wird beim nächsten Versuch gesendet.
  }
}

/** Was von dieser Zählung noch nicht gesendet ist, je Material. */
export const pendingCounts = (sessionId: string): Pending => read(sessionId)

/** Eine getippte Menge festhalten, bis der Server sie bestätigt hat. */
export function keepCount(sessionId: string, itemId: string, text: string, at: number) {
  write(sessionId, { ...read(sessionId), [itemId]: { text, at } })
}

/** Der Server hat `text` gespeichert; wurde inzwischen weitergetippt, bleibt der neuere Stand stehen. */
export function countSaved(sessionId: string, itemId: string, text: string) {
  const pending = read(sessionId)
  if (pending[itemId]?.text !== text) return
  delete pending[itemId]
  write(sessionId, pending)
}

/** Alles Gemerkte löschen; mit `keepSessionId` bleibt nur diese Zählung (ältere sind abgeschlossen oder verworfen). */
export function clearCountQueue(keepSessionId?: string) {
  try {
    for (let i = localStorage.length - 1; i >= 0; i--) {
      const key = localStorage.key(i)
      if (key?.startsWith(PREFIX) && key !== PREFIX + keepSessionId) localStorage.removeItem(key)
    }
  } catch {
    // Kein Speicher verfügbar.
  }
}
