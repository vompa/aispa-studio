/**
 * Auswahl der laufenden Buchung, damit sie den Umweg über die Anmeldung übersteht – auch die Weiterleitung zu Google oder Apple.
 * Ohne Angaben zur Person; liegt nur in diesem Tab.
 */
export type BookingDraft = {
  locationId: string
  treatmentId: string
  start: string
  wish: 'Female' | 'Male' | null
  slotPrice: number | null
  shortNoticeBefore: string | null
}

const KEY = 'aispa.buchung'
const LIFETIME_MS = 30 * 60_000

export function saveDraft(draft: BookingDraft) {
  try {
    sessionStorage.setItem(KEY, JSON.stringify({ ...draft, savedAt: Date.now() }))
  } catch {
    // Ohne Speicher beginnt die Buchung nach der Anmeldung von vorn.
  }
}

export function readDraft(): BookingDraft | null {
  try {
    const stored = JSON.parse(sessionStorage.getItem(KEY) ?? 'null') as (BookingDraft & { savedAt: number }) | null
    return stored && Date.now() - stored.savedAt < LIFETIME_MS ? stored : null
  } catch {
    return null
  }
}

export function clearDraft() {
  try {
    sessionStorage.removeItem(KEY)
  } catch {
    // Ohne Speicher gibt es nichts zu löschen.
  }
}
