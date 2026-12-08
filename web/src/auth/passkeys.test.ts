import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../api/client'
import { addPasskey as addCustomerPasskey, signInWithPasskey as signInCustomer } from '../booking/passkeys'
import { addPasskey, signInWithPasskey } from './passkeys'

// ADR 0113: Die Optionen kommen über den typisierten Client (Schemas PasskeyRequestOptions und PasskeyCreationOptions), nicht über fetch.
const requestOptions = { challenge: 'abc', rpId: 'localhost', userVerification: 'preferred' }
const creationOptions = {
  challenge: 'abc',
  rp: { name: 'AISPA Studio' },
  user: { id: 'dQ', name: 'lena@example.at', displayName: 'Lena' },
  pubKeyCredParams: [{ type: 'public-key', alg: -7 }],
}

type Answer = { data?: unknown; response: Response }
const answers = new Map<string, Answer>()
const post = vi.fn(async (path: string, _init?: unknown) => answers.get(path) ?? { response: new Response(null, { status: 404 }) })

const ok = (data?: unknown): Answer => ({ data, response: new Response(null, { status: data === undefined ? 204 : 200 }) })

beforeEach(() => {
  answers.clear()
  post.mockClear()
  vi.spyOn(api, 'POST').mockImplementation(post as unknown as typeof api.POST)
  vi.stubGlobal('PublicKeyCredential', {
    parseRequestOptionsFromJSON: vi.fn((json: unknown) => ({ parsed: json })),
    parseCreationOptionsFromJSON: vi.fn((json: unknown) => ({ parsed: json })),
  })
  Object.defineProperty(navigator, 'credentials', {
    configurable: true,
    value: { get: vi.fn(async () => ({ id: 'anmeldung' })), create: vi.fn(async () => ({ id: 'neu' })) },
  })
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('Passkeys des Teams', () => {
  it('holt die Optionen über api.POST, übergibt sie dem Browser und meldet an', async () => {
    answers.set('/api/v1/auth/passkey/request-options', ok(requestOptions))
    answers.set('/api/v1/auth/passkey/login', ok())

    await expect(signInWithPasskey()).resolves.toBe(true)

    expect(PublicKeyCredential.parseRequestOptionsFromJSON).toHaveBeenCalledWith(requestOptions)
    expect(navigator.credentials.get).toHaveBeenCalledWith({ publicKey: { parsed: requestOptions } })
    expect(post).toHaveBeenCalledWith('/api/v1/auth/passkey/login', { body: { credentialJson: JSON.stringify({ id: 'anmeldung' }) } })
  })

  it('bricht ohne Optionen ab, ohne den Browser zu fragen', async () => {
    await expect(signInWithPasskey()).resolves.toBe(false)
    await expect(addPasskey()).resolves.toBe(false)

    expect(navigator.credentials.get).not.toHaveBeenCalled()
    expect(navigator.credentials.create).not.toHaveBeenCalled()
  })

  it('legt einen weiteren Passkey mit den Optionen zum Anlegen an', async () => {
    answers.set('/api/v1/auth/passkey/creation-options', ok(creationOptions))
    answers.set('/api/v1/auth/passkey', ok())

    await expect(addPasskey()).resolves.toBe(true)

    expect(PublicKeyCredential.parseCreationOptionsFromJSON).toHaveBeenCalledWith(creationOptions)
    expect(post).toHaveBeenCalledWith('/api/v1/auth/passkey', { body: { credentialJson: JSON.stringify({ id: 'neu' }) } })
  })
})

describe('Passkeys im Kundenbereich', () => {
  it('nutzt die eigenen Endpunkte unter /api/online', async () => {
    answers.set('/api/online/auth/passkey/request-options', ok(requestOptions))
    answers.set('/api/online/auth/passkey/login', ok({}))
    answers.set('/api/online/auth/passkey/creation-options', ok(creationOptions))
    answers.set('/api/online/auth/passkey', ok())

    await expect(signInCustomer()).resolves.toBe(true)
    await expect(addCustomerPasskey()).resolves.toBe(true)

    expect(post.mock.calls.map(([path]) => path)).toEqual([
      '/api/online/auth/passkey/request-options',
      '/api/online/auth/passkey/login',
      '/api/online/auth/passkey/creation-options',
      '/api/online/auth/passkey',
    ])
  })
})
