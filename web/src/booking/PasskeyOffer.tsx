import { useState } from 'react'
import { Alert, Status } from './components'
import { useT } from './i18n'
import { useLeave } from './passkeyLoader'
import { addPasskey } from './passkeys'
import { useSession } from './session'

/** Schlüssel je Konto ohne die Mailadresse im Klartext. */
async function dismissedKey(email: string) {
  const hash = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(email.trim().toLowerCase()))
  const hex = Array.from(new Uint8Array(hash, 0, 8), (b) => b.toString(16).padStart(2, '0')).join('')
  return `aispa.passkeyOfferDismissed.${hex}`
}

/** „Nicht jetzt“ für diesen Besuch, falls sich der Speicher nicht beschreiben lässt. */
const unsaved = new Set<string>()

/** Nur auf Geräten mit Gesicht, Fingerabdruck oder PIN, und nur bis der Gast „Nicht jetzt“ sagt. */
// eslint-disable-next-line react/only-export-components
export async function isOfferWanted(email: string): Promise<boolean> {
  if (!(await window.PublicKeyCredential.isUserVerifyingPlatformAuthenticatorAvailable?.())) return false
  const key = await dismissedKey(email)
  if (unsaved.has(key)) return false
  try {
    return localStorage.getItem(key) === null
  } catch {
    return true
  }
}

export function PasskeyOffer() {
  const { t } = useT()
  const { session, refresh } = useSession()
  const [state, setState] = useState<'open' | 'busy' | 'added' | 'later'>('open')
  const [failed, setFailed] = useState(false)
  const dialog = useLeave()

  async function setUp() {
    if (state === 'busy') return
    setFailed(false)
    setState('busy')
    const outcome = await addPasskey(dialog.start())
    // Ein inzwischen gewähltes „Nicht jetzt“ bleibt stehen.
    setState((now) => (outcome === 'done' ? 'added' : now === 'later' ? now : 'open'))
    setFailed(outcome === 'failed')
    if (outcome === 'done') await refresh()
  }

  function later(email: string) {
    dialog.stop()
    setState('later')
    void dismissedKey(email).then((key) => {
      try {
        localStorage.setItem(key, '1')
      } catch {
        unsaved.add(key)
      }
    })
  }

  if (state === 'added')
    return (
      <Status tone="success" focus>
        {t.passkeyAdded}
      </Status>
    )
  if (state === 'later') return <Status focus>{t.passkeyOfferLaterHint}</Status>
  if (!session || session.passkeyCount > 0) return null
  return (
    <section className="card" aria-labelledby="passkey-offer">
      <h2 id="passkey-offer">{t.passkeyOfferTitle}</h2>
      <p>{t.passkeyOfferText}</p>
      {failed && <Alert>{t.passkeyAddFailed}</Alert>}
      <div className="actions">
        <button type="button" onClick={setUp} aria-disabled={state === 'busy'}>
          {t.passkeyOfferSetUp}
        </button>
        <button type="button" className="link" onClick={() => later(session.email)}>
          {t.passkeyOfferLater}
        </button>
      </div>
    </section>
  )
}
