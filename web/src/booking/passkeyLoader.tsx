import { useEffect, useRef, useState, type ComponentType, type ReactNode } from 'react'
import { useSession } from './session'

export function passkeysSupported(): boolean {
  return typeof window.PublicKeyCredential?.parseRequestOptionsFromJSON === 'function'
}

export const loadPasskeys = () => import('./passkeys')

/** Der Passkey-Code, sobald geladen. Knöpfe erscheinen erst dann: Safari erlaubt den Dialog nur direkt nach dem Klick. */
export function usePasskeys(wanted: boolean) {
  const [passkeys, setPasskeys] = useState<Awaited<ReturnType<typeof loadPasskeys>> | null>(null)
  useEffect(() => {
    if (wanted) loadPasskeys().then(setPasskeys, () => {})
  }, [wanted])
  return passkeys
}

/** Abbruchsignal für das, was der Gast ausgelöst hat: beim nächsten Mal, auf `stop` und beim Verlassen. */
export function useLeave() {
  const current = useRef<AbortController>(null)
  useEffect(() => () => current.current?.abort(), [])
  const stop = () => current.current?.abort()
  return {
    stop,
    start: () => {
      stop()
      return (current.current = new AbortController()).signal
    },
  }
}

/** So lange wartet „Meine Termine“ höchstens auf das Angebot; später wird es nicht mehr oben eingeschoben. */
const OfferWait = 1500

/**
 * Angebot, nach der Anmeldung einen Passkey einzurichten. `undefined`, solange noch geprüft wird, damit die Seite beides
 * zusammen zeigen kann und nichts springt.
 */
export function usePasskeyOffer(): ReactNode | undefined {
  const { session } = useSession()
  const email = session && session.passkeyCount === 0 && passkeysSupported() ? session.email : null
  // Einmal entschieden, bleibt es: So steht nach dem Einrichten die Bestätigung noch da.
  const [offer, setOffer] = useState<{ Offer: ComponentType } | null | undefined>(undefined)

  useEffect(() => {
    if (!email) return
    const decide = (next: { Offer: ComponentType } | null) => setOffer((o) => (o === undefined ? next : o))
    const late = window.setTimeout(() => decide(null), OfferWait)
    import('./PasskeyOffer')
      .then(async (m) => decide((await m.isOfferWanted(email)) ? { Offer: m.PasskeyOffer } : null))
      .catch(() => decide(null))
    return () => window.clearTimeout(late)
  }, [email])

  if (offer) return <offer.Offer />
  return offer === undefined && email ? undefined : null
}
