import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

/** Service Worker von „Mein Tag“: Der Tagesplan liegt entpackt im Speicher, ohne die Kopfzeilen der komprimierten Netzantwort (ADR 0113). */
describe('Service Worker Mein Tag', () => {
  const source = readFileSync(join(import.meta.dirname, '..', '..', 'public', 'mein-tag', 'sw.js'), 'utf8')
  const plan = 'https://spa.example/api/v1/reports/locations/l1/day-plan?date=2027-03-01'

  function runWorker(network: () => Promise<Response>, stored?: Response) {
    const listeners: Record<string, (event: unknown) => void> = {}
    const entries = new Map<string, Response>()
    if (stored) entries.set(plan, stored)
    const keyOf = (k: string | { url: string }) => (typeof k === 'string' ? k : k.url)
    const cache = {
      put: async (k: string | { url: string }, r: Response) => void entries.set(keyOf(k), r),
      match: async (k: string | { url: string }) => entries.get(keyOf(k))?.clone(),
      keys: async () => [...entries.keys()].map((url) => ({ url })),
      delete: async (k: string | { url: string }) => entries.delete(keyOf(k)),
    }
    const self = {
      location: { origin: 'https://spa.example' },
      addEventListener: (n: string, f: (e: unknown) => void) => (listeners[n] = f),
      clients: {},
    }
    new Function('self', 'caches', 'fetch', source)(self, { open: async () => cache, keys: async () => [] }, network)
    const request = () =>
      new Promise<Response>((resolve) =>
        listeners.fetch({
          request: { method: 'GET', mode: 'cors', url: plan },
          respondWith: (p: Promise<Response>) => void p.then(resolve),
        }),
      )
    return { entries, request }
  }

  it('Given eine komprimierte Netzantwort When der Plan gespeichert wird Then fehlen Content-Encoding und Content-Length', async () => {
    const compressed = () =>
      Promise.resolve(
        new Response('{"day":"2027-03-01"}', {
          headers: { 'Content-Type': 'application/json', 'Content-Encoding': 'br', 'Content-Length': '20', Vary: 'Accept-Encoding' },
        }),
      )
    const { entries, request } = runWorker(compressed)

    await request()

    const saved = entries.get(plan)!
    expect(saved.headers.get('Content-Encoding')).toBeNull()
    expect(saved.headers.get('Content-Length')).toBeNull()
    expect(saved.headers.get('X-Aispa-Cached-At')).toBeTruthy()
    expect(await saved.text()).toBe('{"day":"2027-03-01"}')
  })

  it('Given ein älterer Eintrag mit Content-Encoding When das Netz fehlt Then kommt der Plan bereinigt und als offline gekennzeichnet', async () => {
    const old = new Response('{"day":"2027-03-01"}', {
      headers: { 'Content-Type': 'application/json', 'Content-Encoding': 'br', 'Content-Length': '20' },
    })
    const { request } = runWorker(() => Promise.reject(new TypeError('offline')), old)

    const response = await request()

    expect(response.headers.get('Content-Encoding')).toBeNull()
    expect(response.headers.get('Content-Length')).toBeNull()
    expect(response.headers.get('X-Aispa-Offline')).toBe('1')
    expect(await response.text()).toBe('{"day":"2027-03-01"}')
  })
})
