import { api } from './api'

// Nachgeladen (passkeyLoader.tsx): Der Kundenbereich bleibt damit unter seiner Größengrenze.
// Alle WebAuthn-Anfragen (Vorschlag, Knopf, Einrichten) laufen nur hier: Es ist immer höchstens eine offen.

/** Die Aufgabe des Servers gilt 5 Minuten (Cookie der Identity); vorher holt sich der Vorschlag eine neue. */
const RenewAfter = 4 * 60_000
/** Frist je Abruf: Ein hängendes Netz darf nichts blockieren. */
const Deadline = 10_000
/** So schnell kann niemand einen Dialog schließen: Der Browser hat ihn gar nicht gezeigt. */
const NoDialog = 1000
/** So oft kommt der Vorschlag nach einem Abbruch am Gerät von selbst wieder. */
const Repeats = 3

type Outcome = 'done' | 'cancelled' | 'failed'

/** Die eine offene Anfrage; eine neue vom Gast ausgelöste bricht sie ab. */
let open: AbortController | null = null
/** Wartende Vorschläge, die weitermachen, sobald der Platz frei ist. */
const waiting = new Set<() => void>()

function claim(leave?: AbortSignal) {
  open?.abort()
  const own = new AbortController()
  if (leave?.aborted) own.abort()
  leave?.addEventListener('abort', () => own.abort())
  return (open = own)
}

function release(own: AbortController) {
  if (open !== own) return
  open = null
  waiting.forEach((go) => go())
}

/** Ein Abruf mit Frist, der mit `signal` abbricht. */
async function timed<T>(run: (signal: AbortSignal) => Promise<T>, signal?: AbortSignal): Promise<T> {
  const end = new AbortController()
  const abort = () => end.abort()
  if (signal?.aborted) abort()
  signal?.addEventListener('abort', abort)
  const late = window.setTimeout(abort, Deadline)
  try {
    return await run(end.signal)
  } finally {
    window.clearTimeout(late)
    signal?.removeEventListener('abort', abort)
  }
}

const options = (kind: 'request' | 'creation', signal: AbortSignal) =>
  timed(async (end) => {
    const response = await fetch(`/api/online/auth/passkey/${kind}-options`, { method: 'POST', signal: end })
    return response.ok ? await response.json() : null
  }, signal)

// Ohne das Abbruchsignal der Seite: Der Server meldet auch an, wenn der Gast schon weitergegangen ist.
const logIn = (credential: Credential) =>
  timed(async (signal) => {
    const body = { credentialJson: JSON.stringify(credential) }
    return (await api.POST('/api/online/auth/passkey/login', { body, signal })).response.ok
  })

/** Bewusst geschlossen ist still; ohne sichtbaren Dialog abgelehnt braucht der Knopf eine Meldung. */
function outcomeOf(error: unknown, own: AbortSignal, shown: number): Outcome {
  if (own.aborted) return 'cancelled'
  return (error as { name?: string } | null)?.name === 'NotAllowedError' && Date.now() - shown >= NoDialog ? 'cancelled' : 'failed'
}

/** Anmeldung im Kundenbereich per Passkey über den Knopf (eigene Endpunkte, getrennt von den Konten des Teams). */
export async function signInWithPasskey(leave: AbortSignal): Promise<Outcome> {
  const own = claim(leave)
  let shown = 0
  try {
    const json = await options('request', own.signal)
    if (own.signal.aborted) return 'cancelled'
    if (!json) return 'failed'
    const publicKey = PublicKeyCredential.parseRequestOptionsFromJSON(json)
    shown = Date.now()
    const credential = await navigator.credentials.get({ publicKey, signal: own.signal })
    if (own.signal.aborted) return 'cancelled'
    if (credential && (await logIn(credential))) return 'done'
    return own.signal.aborted ? 'cancelled' : 'failed'
  } catch (e) {
    return outcomeOf(e, own.signal, shown)
  } finally {
    release(own)
  }
}

export async function addPasskey(leave: AbortSignal): Promise<Outcome> {
  const own = claim(leave)
  let shown = 0
  try {
    const json = await options('creation', own.signal)
    if (own.signal.aborted) return 'cancelled'
    if (!json) return 'failed'
    const publicKey = PublicKeyCredential.parseCreationOptionsFromJSON(json)
    shown = Date.now()
    const credential = await navigator.credentials.create({ publicKey, signal: own.signal })
    if (own.signal.aborted) return 'cancelled'
    if (!credential) return 'failed'
    const body = { credentialJson: JSON.stringify(credential) }
    const stored = await timed(async (signal) => (await api.POST('/api/online/auth/passkey', { body, signal })).response.ok)
    return stored ? 'done' : 'failed'
  } catch (e) {
    return outcomeOf(e, own.signal, shown)
  } finally {
    release(own)
  }
}

/**
 * Vorschlag im Mailfeld: wartet still, bis der Gast dort einen Passkey wählt oder `stop` abbricht. Er ruht, solange eine
 * andere Anfrage offen oder die Seite verdeckt ist. Scheitert das Warten, gibt es keine Meldung; `rejected` meldet erst den
 * zweiten gewählten Passkey, mit dem die Anmeldung nicht gelingt. `signedIn(false)`: Der Gast ist schon weitergegangen.
 */
export async function suggestPasskey(stop: AbortSignal, signedIn: (stillHere: boolean) => void, rejected: () => void) {
  if (!(await PublicKeyCredential.isConditionalMediationAvailable?.())) return

  let round: AbortController | null = null
  let resume: (() => void) | null = null
  let refused = 0
  let closed = 0
  const go = () => resume?.()
  const pause = () => new Promise<void>((done) => (resume = done))
  const end = () => {
    round?.abort()
    go()
  }
  // Die Aufgabe liegt in einem Cookie je Browser, ein anderer Tab überschreibt sie: beim Sichtbarwerden immer neu holen.
  const visibility = () => {
    closed = 0
    end()
  }
  stop.addEventListener('abort', end)
  document.addEventListener('visibilitychange', visibility)
  window.addEventListener('online', go)
  waiting.add(go)

  try {
    while (!stop.aborted) {
      if (open || document.visibilityState === 'hidden') {
        await pause()
        continue
      }
      const own = (round = claim(stop))
      let renew: number | undefined
      let again = false
      try {
        const json = await options('request', own.signal)
        if (json && !own.signal.aborted) {
          const publicKey = PublicKeyCredential.parseRequestOptionsFromJSON(json)
          const asked = Date.now()
          renew = window.setTimeout(() => own.abort(), RenewAfter)
          const credential = await navigator.credentials.get({ publicKey, mediation: 'conditional', signal: own.signal })
          // Abgelaufen: Der Server könnte nur ablehnen, also neu anbieten statt absenden.
          again = Date.now() - asked >= RenewAfter
          if (credential && !own.signal.aborted && !again) {
            // Still ist nur das Warten: Scheitert das Netz nach der Wahl, sagt die Seite das sofort.
            const accepted = await logIn(credential).catch(() => null)
            if (accepted) return signedIn(!stop.aborted)
            if (!stop.aborted && (accepted === null || ++refused > 1)) rejected()
            again = accepted === false
          }
        }
      } catch (e) {
        again = (e as { name?: string } | null)?.name === 'NotAllowedError' && closed++ < Repeats
      } finally {
        window.clearTimeout(renew)
        release(own)
      }
      // Selbst abgebrochen (Erneuern, Knopf) geht es gleich weiter; nach einem Netzfehler erst beim nächsten Ereignis.
      if (!again && !own.signal.aborted) await pause()
    }
  } finally {
    waiting.delete(go)
    stop.removeEventListener('abort', end)
    document.removeEventListener('visibilitychange', visibility)
    window.removeEventListener('online', go)
  }
}
