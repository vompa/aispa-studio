import { useEffect, useState } from 'react'
import { api } from '../api/client'
import { passkeysSupported, signInWithPasskey } from '../auth/passkeys'

/** So lange wartet die Seite auf die Betriebsart, bevor sie den Passwort-Link zeigt (Millisekunden). */
const ANSWER_TIMEOUT = 3000

/** Anmeldung am Handy: Passkey direkt in der App; ein Passwort gibt es nur im Einzelplatz, dort führt ein Link zur Anmeldeseite. */
export function SignIn({ onSignedIn }: { onSignedIn: () => void }) {
  const [failed, setFailed] = useState(false)
  const [busy, setBusy] = useState(false)
  const [withPassword, setWithPassword] = useState<boolean | null>(null)

  useEffect(() => {
    // Ohne Antwort bleibt der Link: Im Einzelplatz ist er der einzige Weg.
    const timer = setTimeout(() => setWithPassword((known) => known ?? true), ANSWER_TIMEOUT)
    api.GET('/api/v1/system/modules').then(
      ({ data }) => setWithPassword(data?.standalone !== false),
      () => setWithPassword(true),
    )
    return () => clearTimeout(timer)
  }, [])

  async function passkey() {
    if (busy) return
    setBusy(true)
    setFailed(false)
    let ok = false
    try {
      ok = await signInWithPasskey()
    } catch {
      ok = false
    }
    setBusy(false)
    if (ok) onSignedIn()
    else setFailed(true)
  }

  return (
    <>
      <h2>Bitte anmelden</h2>
      <p>Die App zeigt die eigenen Termine. Dafür braucht es die Anmeldung.</p>
      {passkeysSupported() && (
        <div className="actions">
          <button type="button" aria-disabled={busy || undefined} onClick={() => void passkey()}>
            Mit Passkey anmelden
          </button>
        </div>
      )}
      {failed && (
        <p role="alert">
          {withPassword === false
            ? 'Die Anmeldung mit Passkey hat nicht geklappt. Bitte noch einmal versuchen. Fehlt der Passkey, schickt die Leitung einen neuen Anmeldelink.'
            : 'Die Anmeldung mit Passkey hat nicht geklappt. Bitte noch einmal versuchen oder mit Passwort anmelden.'}
        </p>
      )}
      {withPassword && (
        <>
          <p>
            <a href="/anmelden/?zurueck=/mein-tag/">Mit Passwort anmelden</a>
          </p>
          <p className="muted">Nach dem Anmelden mit Passwort geht es von selbst hierher zurück.</p>
        </>
      )}
      {withPassword === false && !passkeysSupported() && (
        <p>Dieser Browser kann keine Passkeys. Bitte einen aktuellen Browser verwenden.</p>
      )}
    </>
  )
}
