import { act, cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, beforeAll, beforeEach, expect, it, vi } from 'vitest'
import { BookingApp } from './BookingApp'
import { applySpaFromUrl } from './spa'

// Eigene Datei: applySpaFromUrl hängt sich für die Laufzeit an den gemeinsamen Client.
const SPA_A = '11111111-1111-1111-1111-111111111111'
let locationUrl: string

const location = () => ({
  id: 'loc-1',
  name: 'Wien Innere Stadt',
  timeZone: 'Europe/Vienna',
  currency: 'EUR',
  openingHours: [],
  bookingEnabled: true,
  mailAvailable: true,
  cancellationDeadlineHours: 24,
  contact: { street: null, postalCode: null, city: null, phone: null, email: null, directions: null },
  privacyUrl: locationUrl,
})

function reply(request: Request): { status: number; body?: unknown } {
  const path = new URL(request.url).pathname
  if (path === '/api/online/locations') return { status: 200, body: [location()] }
  if (path === '/api/online/locations/loc-1/treatments')
    return { status: 200, body: [{ id: 'tr-1', name: 'Klassische Massage', durationMinutes: 50, price: 79, currency: 'EUR' }] }
  if (path === '/api/online/locations/loc-1/availability')
    return {
      status: 200,
      body: {
        locationId: 'loc-1',
        treatmentId: 'tr-1',
        timeZone: 'Europe/Vienna',
        firstBookableDate: '2027-03-01',
        lastBookableDate: '2027-05-30',
        days: [{ date: '2027-03-01', times: ['2027-03-01T09:15:00Z'] }],
      },
    }
  // Wie der Server: Die Kopfzeile geht vor, sonst gilt das Spa des angemeldeten Kontos (hier Spa B).
  if (path === '/api/online/imprint') {
    const spa = request.headers.get('X-Aispa-Spa') === SPA_A ? 'a' : 'b'
    return { status: 200, body: { privacyUrl: `https://spa-${spa}.example/datenschutz` } }
  }
  return { status: 404 }
}

beforeAll(() => {
  localStorage.setItem('aispa.spa', SPA_A)
  applySpaFromUrl()
})

beforeEach(() => {
  window.location.hash = ''
  localStorage.setItem('aispa.sprache', 'de')
  sessionStorage.clear()
  vi.stubGlobal(
    'fetch',
    vi.fn(async (request: Request) => {
      const { status, body } = reply(request)
      return new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
    }),
  )
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

async function openDetails() {
  fireEvent.click(await screen.findByRole('radio', { name: /Klassische Massage/ }))
  fireEvent.click(screen.getByRole('button', { name: 'Weiter' }))
  const times = await screen.findByRole('group', { name: /Uhrzeit/ })
  fireEvent.click(within(times).getByRole('radio', { name: '10:15' }))
  fireEvent.click(screen.getByRole('button', { name: 'Weiter' }))
  await screen.findByRole('heading', { name: 'Ihre Angaben' })
}

const footerLink = () => screen.findByRole('link', { name: /^Datenschutz\s*\(/ })

it('nennt nach einem Mail-Link ohne ?spa= im Häkchen und im Fuß die Erklärung des Spas, an dem gebucht wird', async () => {
  locationUrl = 'https://spa-a.example/datenschutz'
  window.location.hash = '#/termin/abcdefghijklmnopqrstuvwxyz'
  render(<BookingApp />)
  expect((await footerLink()).getAttribute('href')).toBe('https://spa-b.example/datenschutz')

  await act(async () => {
    window.location.hash = '#/'
    window.dispatchEvent(new HashChangeEvent('hashchange'))
  })
  await openDetails()

  expect(screen.getByRole('link', { name: /Datenschutzhinweis.*neuem Tab/ }).getAttribute('href')).toBe(locationUrl)
  expect((await footerLink()).getAttribute('href')).toBe(locationUrl)
})

it('macht aus einer Adresse ohne https keinen Link', async () => {
  locationUrl = 'http://spa.example/x'
  render(<BookingApp />)
  await openDetails()

  expect(screen.queryByRole('link', { name: /Datenschutzhinweis/ })).toBeNull()
  expect(screen.getByRole('checkbox', { name: /Ich habe verstanden/ })).toBeTruthy()
})
