// Fotografiert Web-Seiten für die Hilfe (web/src/help/images/web/*.png), Liste in help-images.json; jede Aufnahme nennt ihren Pfad
// (`path`, z. B. `/mein-tag/`), denn unter `/` gibt es seit Slice 103 keine Team-Oberfläche mehr.
// Braucht eine laufende Umgebung mit Testdaten (z. B. `docker compose up -d --build` oder Aspire) und meldet sich mit den
// Testkonten an (POST /api/auth/dev/login, nur in der Entwicklung). Die Bilder der Windows-App macht scripts/help-images.sh.
// Aufruf: node scripts/help-images.mjs [Basisadresse, Standard http://localhost:5173] [Name …]
// Danach im Hauptordner: python3 scripts/help-images-shrink.py
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { chromium } from 'playwright-core'

const base = process.argv[2] ?? 'http://localhost:5173'
const only = process.argv.slice(3)
const here = import.meta.dirname
const shots = JSON.parse(readFileSync(join(here, 'help-images.json'), 'utf8'))
const accounts = {
  Owner: 'inhaberin',
  Manager: 'leitung.wien',
  Reception: 'empfang.wien',
  Therapist: 'lena.huber',
}

// Ein vorhandener Browser genügt: CHROMIUM_PATH oder sonst das installierte Google Chrome.
const launch = process.env.CHROMIUM_PATH ? { executablePath: process.env.CHROMIUM_PATH } : { channel: 'chrome' }
const browser = await chromium.launch({ ...launch, args: ['--lang=de-AT'], env: { ...process.env, LANG: 'de_AT.UTF-8' } })
let failed = 0
for (const shot of shots.filter((s) => only.length === 0 || only.includes(s.name))) {
  if (!shot.path?.startsWith('/')) {
    failed++
    console.error(`${shot.name}: Pfad fehlt (path, z. B. "/mein-tag/")`)
    continue
  }
  const phone = shot.phone ?? shot.path.startsWith('/mein-tag')
  const context = await browser.newContext({
    viewport: phone ? { width: 400, height: 860 } : { width: 1440, height: 900 },
    deviceScaleFactor: 1,
    locale: 'de-AT',
    timezoneId: 'Europe/Vienna',
    colorScheme: 'light',
  })
  const page = await context.newPage()
  // Bilder mit „Als Nächstes“ brauchen einen Termin, der noch kommt: die Uhr des Browsers steht am nächsten Morgen, egal wann das Skript läuft.
  if (shot.nextMorning) {
    const morning = new Date()
    morning.setDate(morning.getDate() + 1)
    morning.setHours(8, 30, 0, 0)
    await page.clock.setFixedTime(morning)
  }
  try {
    if (shot.customer) await signInCustomer(page, shot.customer)
    else if (!shot.pairDisplay) {
      const login = await page.request.post(`${base}/api/auth/dev/login`, {
        data: { email: `${accounts[shot.role] ?? shot.role}@demo.aispa.test`, persistent: false },
      })
      if (!login.ok()) throw new Error(`Anmeldung als ${shot.role}: ${login.status()}`)
    }
    await page.goto(base + shot.path)
    if (shot.pairDisplay) await pairDisplay(page)
    await page.waitForLoadState('networkidle')
    if (shot.nav) await page.getByRole('button', { name: shot.nav, exact: true }).first().click()
    for (const step of shot.steps ?? []) await run(page, step)
    await page.waitForLoadState('networkidle')
    await page.waitForTimeout(400)
    await page.screenshot({ path: join(here, '..', 'src', 'help', 'images', 'web', `${shot.name}.png`), fullPage: false })
    console.log(`${shot.name}.png`)
  } catch (e) {
    failed++
    console.error(`${shot.name}: ${e.message.split('\n')[0]}`)
  }
  await context.close()
}
await browser.close()
process.exit(failed ? 1 : 0)

async function run(page, step) {
  if (step.click)
    await page
      .getByRole('button', { name: step.click, exact: step.exact ?? false })
      .first()
      .click()
  if (step.tab)
    await page
      .getByRole(step.role ?? 'button', { name: step.tab, exact: true })
      .first()
      .click()
  if (step.text)
    await page
      .getByText(step.text, { exact: step.exact ?? false })
      .first()
      .click()
  if (step.css)
    await page
      .locator(step.css)
      .nth(step.index ?? 0)
      .click()
  if (step.fill) await page.getByLabel(step.fill[0]).first().fill(step.fill[1])
  if (step.select) await page.getByLabel(step.select[0]).first().selectOption({ label: step.select[1] })
  if (step.scroll)
    await page
      .getByText(step.scroll, { exact: step.exact ?? false })
      .first()
      .scrollIntoViewIfNeeded()
  await page.waitForLoadState('networkidle')
  await page.waitForTimeout(step.wait ?? 200)
}

// Kunden-App: Anmeldung wie ein Gast mit Code per Mail; den Code liest das Skript aus Mailpit (Port 8025 desselben Rechners).
async function signInCustomer(page, email) {
  const mailpit = process.env.MAILPIT_URL ?? `http://${new URL(base).hostname}:8025`
  const sent = await page.request.post(`${base}/api/online/auth/code`, { data: { email, language: 'de' } })
  if (!sent.ok()) throw new Error(`Code für ${email}: ${sent.status()}`)
  let code = null
  for (let i = 0; i < 20 && !code; i++) {
    await page.waitForTimeout(300)
    const found = await (await page.request.get(`${mailpit}/api/v1/search?query=to:${email}`)).json()
    if (found.messages?.length) {
      const mail = await (await page.request.get(`${mailpit}/api/v1/message/${found.messages[0].ID}`)).json()
      code = /(\d{6})/.exec(mail.Text)?.[1] ?? null
    }
  }
  if (!code) throw new Error(`Kein Anmeldecode für ${email} in Mailpit`)
  const verified = await page.request.post(`${base}/api/online/auth/code/verify`, { data: { email, code } })
  if (!verified.ok()) throw new Error(`Anmeldung als ${email}: ${verified.status()}`)
}

// Tafel im Pausenraum: Die Anzeige zeigt ihren Kopplungscode, die Leitung koppelt ihn (hier die Inhaberin im eigenen Kontext).
async function pairDisplay(page) {
  await page
    .locator('.code')
    .getByText(/^[A-Z0-9]{4}-[A-Z0-9]{4}$/)
    .waitFor()
  const code = (await page.locator('.code').textContent())?.trim()
  const owner = await browser.newContext()
  try {
    const login = await owner.request.post(`${base}/api/auth/dev/login`, {
      data: { email: 'inhaberin@demo.aispa.test', persistent: false },
    })
    if (!login.ok()) throw new Error(`Anmeldung als Inhaberin: ${login.status()}`)
    const locations = await (await owner.request.get(`${base}/api/v1/locations`)).json()
    const paired = await owner.request.post(`${base}/api/v1/displays`, {
      data: { name: 'Pausenraum', code, locationId: locations.find((l) => l.name.startsWith('Wien')).id },
    })
    if (!paired.ok()) throw new Error(`Kopplung: ${paired.status()} ${await paired.text()}`)
  } finally {
    await owner.close()
  }
  await page.getByText('Heute im Dienst').first().waitFor({ timeout: 15000 })
}
