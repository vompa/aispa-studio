import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { StrictMode } from 'react'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import { BookingApp } from './BookingApp'

type Reply = { status: number; body?: unknown }

const guest = { email: 'mia@example.at', firstName: 'Mia', lastName: 'Konto', phone: null, hasProfile: true, passkeyCount: 0 }

let routes: Record<string, () => Reply>
const posted: string[] = []

/** Eine Anfrage an das Gerät, die offen bleibt, bis der Test wählt oder schließt oder die Seite sie abbricht. */
type Asked = { kind: 'conditional' | 'modal' | 'create'; settled: boolean; pick: () => void; close: () => void }
let asked: Asked[]
let most = 0
const open = () => asked.filter((a) => !a.settled)
const last = () => asked[asked.length - 1]
let cookie = 0
let silentHangs = false
let loginAnswers: Promise<unknown> | undefined

function ask(kind: Asked['kind'], challenge: number, signal?: AbortSignal) {
  return new Promise((resolve, reject) => {
    if (signal?.aborted) return reject(new DOMException('abgebrochen', 'AbortError'))
    const entry: Asked = {
      kind,
      settled: false,
      pick: () => {
        entry.settled = true
        resolve({ id: 'x', challenge })
      },
      close: () => {
        entry.settled = true
        reject(new DOMException('geschlossen', 'NotAllowedError'))
      },
    }
    asked.push(entry)
    most = Math.max(most, open().length)
    signal?.addEventListener('abort', () => {
      entry.settled = true
      reject(new DOMException('abgebrochen', 'AbortError'))
    })
  })
}

/** Der Gast braucht eine Weile, bis er einen Dialog schließt. */
function closeAfterAWhile(entry: Asked) {
  const later = Date.now() + 5000
  vi.spyOn(Date, 'now').mockReturnValue(later)
  entry.close()
}

function visibility(state: 'visible' | 'hidden') {
  vi.spyOn(document, 'visibilityState', 'get').mockReturnValue(state)
  document.dispatchEvent(new Event('visibilitychange'))
}

// Nachgeladene Teile vorab übersetzen, sonst wartet ein `findBy` unter Last zu kurz.
beforeAll(() => Promise.all([import('./passkeys'), import('./PasskeyOffer')]))

beforeEach(() => {
  window.location.hash = ''
  localStorage.clear()
  localStorage.setItem('aispa.sprache', 'de')
  sessionStorage.clear()
  posted.length = 0
  asked = []
  most = 0
  cookie = 0
  silentHangs = false
  loginAnswers = undefined
  routes = {
    'GET /api/online/me': () => ({ status: 401 }),
    'GET /api/online/me/appointments': () => ({ status: 200, body: [] }),
    'GET /api/online/me/waitlist': () => ({ status: 200, body: [] }),
    'GET /api/online/auth/providers': () => ({ status: 200, body: { external: [] } }),
    'GET /api/online/auth/links': () => ({ status: 200, body: { providers: [], pending: null } }),
    'POST /api/online/auth/passkey/request-options': () => ({ status: 200, body: { challenge: ++cookie } }),
    'POST /api/online/auth/passkey/creation-options': () => ({ status: 200, body: { challenge: ++cookie } }),
  }
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: Request | string, init?: RequestInit) => {
      const request = typeof input === 'string' ? new Request(new URL(input, 'http://localhost'), { method: init?.method }) : input
      const route = `${request.method} ${new URL(request.url).pathname}`
      if (request.method === 'POST') posted.push(route)
      // Ein hängendes Netz: antwortet erst, wenn die Seite abbricht.
      if (silentHangs && route.endsWith('request-options')) {
        silentHangs = false
        await new Promise((_, reject) => init?.signal?.addEventListener('abort', () => reject(new DOMException('ab', 'AbortError'))))
      }
      if (route === 'POST /api/online/auth/passkey/login') {
        await loginAnswers
        const sent = JSON.parse(((await request.json()) as { credentialJson: string }).credentialJson) as { challenge: number }
        return new Response(null, { status: sent.challenge === cookie ? 204 : 401 })
      }
      const reply = routes[route]?.() ?? { status: 404 }
      return new Response(reply.body === undefined ? null : JSON.stringify(reply.body), {
        status: reply.status,
        headers: { 'Content-Type': 'application/json' },
      })
    }),
  )
  vi.stubGlobal('PublicKeyCredential', {
    parseRequestOptionsFromJSON: (json: unknown) => json,
    parseCreationOptionsFromJSON: (json: unknown) => json,
    isConditionalMediationAvailable: async () => true,
    isUserVerifyingPlatformAuthenticatorAvailable: async () => true,
  })
  Object.defineProperty(navigator, 'credentials', {
    configurable: true,
    value: {
      create: ({ publicKey, signal }: { publicKey: { challenge: number }; signal?: AbortSignal }) =>
        ask('create', publicKey.challenge, signal),
      get: ({ publicKey, mediation, signal }: { publicKey: { challenge: number }; mediation?: string; signal?: AbortSignal }) =>
        ask(mediation === 'conditional' ? 'conditional' : 'modal', publicKey.challenge, signal),
    },
  })
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
  Reflect.deleteProperty(navigator, 'credentials')
})

const start = (hash: string) => {
  window.location.hash = hash
  return render(
    <StrictMode>
      <BookingApp />
    </StrictMode>,
  )
}

const press = (name: string) => fireEvent.click(screen.getByRole('button', { name }))
const alerts = () => screen.queryAllByRole('alert').map((e) => e.textContent)

async function toCodeField() {
  fireEvent.change(screen.getByLabelText(/^E-Mail-Adresse/), { target: { value: 'mia@example.at' } })
  press('Code senden')
  await screen.findByLabelText(/^Code aus der E-Mail/)
}

describe('Passkey im Kundenbereich', () => {
  it('Given Vorschlag, Knopf und Wechsel der Schritte Then ist nie mehr als eine Anfrage offen und ein bewusster Abbruch still', async () => {
    routes['POST /api/online/auth/code'] = () => ({ status: 202, body: {} })
    silentHangs = true
    start('#/anmelden')
    await waitFor(() => expect(posted).toContain('POST /api/online/auth/passkey/request-options'))
    expect(screen.getByLabelText(/^E-Mail-Adresse/).getAttribute('autocomplete')).toBe('email webauthn')

    // Der stille Abruf hängt: Der Knopf wartet nicht auf ihn.
    press('Mit Passkey anmelden')
    await waitFor(() => expect(open().map((a) => a.kind)).toEqual(['modal']))

    // Sofort abgelehnt, ohne Dialog: Meldung. Nach einer Weile geschlossen: still, und der Vorschlag wartet wieder.
    open()[0].close()
    await waitFor(() => expect(alerts()).toHaveLength(1))
    await waitFor(() => expect(open().map((a) => a.kind)).toEqual(['conditional']))
    press('Mit Passkey anmelden')
    await waitFor(() => expect(last().kind).toBe('modal'))
    closeAfterAWhile(last())
    await waitFor(() => expect(open().map((a) => a.kind)).toEqual(['conditional']))
    expect(alerts()).toEqual([])

    await toCodeField()
    await waitFor(() => expect(open()).toEqual([]))
    press('Mit Passkey anmelden')
    await waitFor(() => expect(open().map((a) => a.kind)).toEqual(['modal']))
    press('Andere E-Mail-Adresse')
    await waitFor(() => expect(open().map((a) => a.kind)).toEqual(['conditional']))
    expect(most).toBe(1)
    expect(alerts()).toEqual([])
  })

  it('Given ein zweiter Tab, Verdecken und Netzfehler Then meldet erst die zweite Ablehnung, verdeckt ruht der Abruf und danach geht es weiter', async () => {
    start('#/anmelden')
    await waitFor(() => expect(open()).toHaveLength(1))

    // Zu lange offen: nicht absenden, ohne Meldung neu anbieten.
    const clock = vi.spyOn(Date, 'now').mockReturnValue(Date.now() + 6 * 60_000)
    open()[0].pick()
    await waitFor(() => expect(asked).toHaveLength(2))
    clock.mockRestore()
    expect(posted).not.toContain('POST /api/online/auth/passkey/login')
    expect(alerts()).toEqual([])

    // Ein anderer Tab hat die Aufgabe überschrieben: einmal still neu anbieten.
    cookie++
    open()[0].pick()
    await waitFor(() => expect(open()).toHaveLength(1))
    expect(alerts()).toEqual([])
    cookie++
    open()[0].pick()
    await waitFor(() => expect(alerts()).toHaveLength(1))
    await waitFor(() => expect(open()).toHaveLength(1))

    visibility('hidden')
    await waitFor(() => expect(open()).toEqual([]))
    const fetched = cookie
    window.dispatchEvent(new Event('online'))
    expect(cookie).toBe(fetched)

    // Sichtbar ohne Netz scheitert; mit dem Netz folgt genau ein neuer Versuch.
    const reachable = routes['POST /api/online/auth/passkey/request-options']
    routes['POST /api/online/auth/passkey/request-options'] = () => {
      throw new TypeError('offline')
    }
    const before = posted.length
    visibility('visible')
    await waitFor(() => expect(posted.length).toBe(before + 1))
    routes['POST /api/online/auth/passkey/request-options'] = reachable
    await new Promise((r) => setTimeout(r, 30))
    window.dispatchEvent(new Event('online'))
    await waitFor(() => expect(open()).toHaveLength(1))

    // Abbruch am Gerät nach der Wahl: Der Vorschlag steht wieder bereit, aber nicht endlos.
    for (let i = 0; i < 3; i++) {
      open()[0].close()
      await waitFor(() => expect(open()).toHaveLength(1))
    }
    open()[0].close()
    await new Promise((r) => setTimeout(r, 30))
    expect(open()).toEqual([])

    // Gewählt und weitergegangen: angemeldet, aber nicht mehr umgeleitet.
    visibility('visible')
    await waitFor(() => expect(open()).toHaveLength(1))
    let answer = () => {}
    loginAnswers = new Promise<void>((r) => (answer = r))
    open()[0].pick()
    await waitFor(() => expect(posted).toContain('POST /api/online/auth/passkey/login'))
    window.location.hash = '#/impressum'
    await screen.findByRole('heading', { name: 'Impressum' })
    answer()
    await new Promise((r) => setTimeout(r, 50))
    expect(window.location.hash).toBe('#/impressum')

    // Gewählt, aber das Netz ist weg: Das Scheitern bleibt nicht stumm.
    cleanup()
    start('#/anmelden')
    await waitFor(() => expect(open()).toHaveLength(1))
    loginAnswers = Promise.reject(new TypeError('offline'))
    loginAnswers.catch(() => {})
    open()[0].pick()
    await waitFor(() => expect(alerts()).toHaveLength(1))
  })

  it('Given ohne Passkey angemeldet When abgebrochen, abgelehnt oder eingerichtet wird Then bleibt es ohne Meldung, gilt „Nicht jetzt“ dauerhaft und steht die Bestätigung da', async () => {
    let passkeys = 0
    routes['GET /api/online/me'] = () => ({ status: 200, body: { ...guest, passkeyCount: passkeys } })
    routes['POST /api/online/auth/passkey'] = () => {
      passkeys = 1
      return { status: 204 }
    }
    start('#/termine')

    // Angebot und Knopf unter den eigenen Daten: nie zwei Dialoge.
    fireEvent.click(await screen.findByRole('button', { name: 'Einrichten' }))
    await waitFor(() => expect(open()).toHaveLength(1))
    fireEvent.click(await screen.findByRole('button', { name: /Passkey für schnellere/ }))
    await waitFor(() => expect(asked).toHaveLength(2))
    expect(open()).toHaveLength(1)
    closeAfterAWhile(open()[0])
    await new Promise((r) => setTimeout(r, 30))
    expect(alerts()).toEqual([])

    // „Nicht jetzt“ bei offenem Dialog schließt ihn, und das Angebot kommt nicht wieder.
    press('Einrichten')
    await waitFor(() => expect(open()).toHaveLength(1))
    press('Nicht jetzt')
    await waitFor(() => expect(open()).toEqual([]))
    expect(screen.queryByRole('button', { name: 'Einrichten' })).toBeNull()
    await waitFor(() => expect(Object.keys(localStorage).join()).toContain('passkeyOfferDismissed'))
    expect(Object.entries(localStorage).join()).not.toContain('mia@example.at')

    cleanup()
    start('#/termine')
    await screen.findByRole('heading', { name: 'Kommende Termine' })
    expect(screen.queryByRole('button', { name: 'Einrichten' })).toBeNull()

    // Ein anderes Gerät: Einrichten klappt, die Bestätigung bleibt, obwohl das Konto jetzt einen Passkey hat.
    cleanup()
    localStorage.clear()
    localStorage.setItem('aispa.sprache', 'de')
    start('#/termine')
    fireEvent.click(await screen.findByRole('button', { name: 'Einrichten' }))
    await waitFor(() => expect(open()).toHaveLength(1))
    open()[0].pick()

    expect(await screen.findByText(/^Eingerichtet/)).toBeTruthy()
    await waitFor(() => expect(screen.queryByRole('button', { name: /Passkey für schnellere/ })).toBeNull())
    expect(screen.queryByRole('button', { name: 'Nicht jetzt' })).toBeNull()
    expect(most).toBe(1)
  })

  it('Given der Speicher lässt sich nicht beschreiben When „Nicht jetzt“ gewählt wird Then gilt das für den Besuch', async () => {
    routes['GET /api/online/me'] = () => ({ status: 200, body: { ...guest, email: 'voll@example.at' } })
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('voll', 'QuotaExceededError')
    })
    start('#/termine')
    fireEvent.click(await screen.findByRole('button', { name: 'Nicht jetzt' }))
    await new Promise((r) => setTimeout(r, 30))

    cleanup()
    start('#/termine')
    await screen.findByRole('heading', { name: 'Kommende Termine' })
    expect(screen.queryByRole('button', { name: 'Einrichten' })).toBeNull()
  })
})
