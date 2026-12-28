import { useEffect, useEffectEvent, useState } from 'react'
import { api, isMailUnavailable } from './api'
import { Alert, Field, Heading } from './components'
import { readDraft } from './draft'
import { useT, type Language } from './i18n'
import googleG from '../assets/signin/google-g.png?no-inline'
import { loadPasskeys, passkeysSupported, useLeave } from './passkeyLoader'
import { navigate, parseRoute } from './router'
import { useSession } from './session'

const appleImages = import.meta.glob<string>('../assets/signin/apple-*.png', { eager: true, query: '?no-inline', import: 'default' })
const appleImage = (lang: Language, color: 'black' | 'white') => appleImages[`../assets/signin/apple-${lang}-${color}.png`]

/** Die Abfrage der Adresse ohne das Ergebnis der Rückkehr, vor allem mit dem Spa (`?spa=…`). */
function queryWithoutResult() {
  const params = new URLSearchParams(window.location.search)
  params.delete('anmeldung')
  const query = params.toString()
  return query && `?${query}`
}

/** Das Ergebnis der Rückkehr gilt nur einmal. */
function forgetResult() {
  window.history.replaceState(null, '', window.location.pathname + queryWithoutResult() + window.location.hash)
}

/** Apples eigenes Knopfbild samt Text: Zeichen und Schrift gibt Apple vor, deshalb kein eigener Text daneben. */
function AppleButtonImage({ lang, label }: { lang: Language; label: string }) {
  return (
    <picture>
      <source media="(prefers-color-scheme: dark)" srcSet={appleImage(lang, 'white')} />
      <img src={appleImage(lang, 'black')} alt={label} width={300} height={44} />
    </picture>
  )
}

/** Anmeldung ohne Passwort: Code per E-Mail, Passkey oder – falls eingerichtet – Google und Apple. */
export function SignInPage({ navigatedHere }: { navigatedHere: boolean }) {
  const { t, lang } = useT()
  const { refresh } = useSession()
  const [email, setEmail] = useState('')
  const [codeSentTo, setCodeSentTo] = useState<string | null>(null)
  const [code, setCode] = useState('')
  // Rückkehr von Google/Apple (?anmeldung=…): entweder fehlt noch der Code an die Adresse, oder es gab einen Fehler.
  const [result, setResult] = useState(() => new URLSearchParams(window.location.search).get('anmeldung'))
  const [pending, setPending] = useState<{ provider: string; email: string } | null>(null)
  const [error, setError] = useState<string | null>(() => (result && result !== 'bestaetigen' ? t.signInFailed : null))
  const failed = t.signInFailed
  const tooMany = t.tooManyRequests
  const [busy, setBusy] = useState(false)
  // Zähler: jeder neue Wert setzt den Fokus ins jeweilige Feld.
  const [emailFocus, setEmailFocus] = useState(0)
  const [codeFocus, setCodeFocus] = useState(1)
  const [providers, setProviders] = useState<string[]>([])

  useEffect(() => {
    api.GET('/api/online/auth/providers').then(
      ({ data }) => setProviders(data?.external ?? []),
      () => setProviders([]),
    )
  }, [])

  useEffect(() => {
    if (result !== 'bestaetigen') return
    api.GET('/api/online/auth/external/pending').then(
      ({ data, response }) => {
        if (!data) return setError(response.status === 429 ? tooMany : failed)
        setPending(data)
        setEmail(data.email)
      },
      () => setError(failed),
    )
  }, [result, failed, tooMany])

  // Ein Fehler gilt nur für diesen Aufruf; „bestaetigen“ bleibt in der Adresse, damit ein Neuladen den Schritt behält.
  useEffect(() => {
    if (result && result !== 'bestaetigen') forgetResult()
  }, [result])

  function otherEmail() {
    dialog.stop()
    setResult(null)
    forgetResult()
    setPending(null)
    setCodeSentTo(null)
    setCode('')
    setEmailFocus((n) => n + 1)
  }

  async function done() {
    await refresh()
    forgetResult()
    // Aus der Buchung gekommen: dort weitermachen. Unter „Meine Termine“ bleibt der Gast dort.
    navigate({ page: parseRoute(window.location.hash).page !== 'mine' && readDraft() ? 'book' : 'mine' })
  }

  // Vorschlag im Mailfeld, nur solange das Feld da ist; wann er ruht, weiß passkeys.ts.
  const emailField = codeSentTo === null && !pending && result !== 'bestaetigen'
  const supported = passkeysSupported()
  const dialog = useLeave()
  const suggestedSignIn = useEffectEvent((stillHere: boolean) => void (stillHere ? done() : refresh()))
  const suggestionRejected = useEffectEvent(() => setError(t.passkeyFailed))

  useEffect(() => {
    if (!supported) return
    const stop = new AbortController()
    // Immer laden, auch ohne Mailfeld: Der Knopf braucht den Code schon vor dem Klick.
    loadPasskeys().then(
      (m) => {
        if (emailField && !stop.signal.aborted) void m.suggestPasskey(stop.signal, suggestedSignIn, suggestionRejected)
      },
      // Ohne den Nachlade-Teil gibt es keinen Vorschlag; der Knopf meldet es beim Drücken.
      () => {},
    )
    return () => stop.abort()
  }, [supported, emailField])

  async function sendCode(event: React.FormEvent) {
    event.preventDefault()
    if (busy) return
    setError(null)
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())) {
      setEmailFocus((n) => n + 1)
      return setError(t.invalidEmail)
    }
    setBusy(true)
    try {
      const { response, error } = await api.POST('/api/online/auth/code', { body: { email: email.trim(), language: lang } })
      if (response.ok) setCodeSentTo(email.trim())
      else if (response.status === 429) setError(tooMany)
      else if (isMailUnavailable(error)) setError(t.codeNoMail)
      else {
        setError(t.invalidEmail)
        setEmailFocus((n) => n + 1)
      }
    } catch {
      setError(t.errorOffline)
    } finally {
      setBusy(false)
    }
  }

  async function verify(event: React.FormEvent) {
    event.preventDefault()
    if (busy || code.replace(/\s/g, '').length !== 6) return
    setError(null)
    setBusy(true)
    try {
      const digits = code.replace(/\s/g, '')
      const { response } = pending
        ? await api.POST('/api/online/auth/external/confirm', { body: { code: digits, language: lang } })
        : await api.POST('/api/online/auth/code/verify', { body: { email: codeSentTo!, code: digits } })
      if (response.ok) await done()
      else if (response.status === 429) setError(tooMany)
      else if (response.status === 404) {
        // Der Zwischenstand von Google/Apple ist abgelaufen: von vorn.
        otherEmail()
        setError(t.signInFailed)
      } else {
        setError(t.codeInvalid)
        setCodeFocus((n) => n + 1)
      }
    } catch {
      setError(t.errorOffline)
    } finally {
      setBusy(false)
    }
  }

  async function passkey() {
    setError(null)
    const signal = dialog.start()
    try {
      const outcome = await (await loadPasskeys()).signInWithPasskey(signal)
      // Angemeldet ist angemeldet, auch wenn der Gast inzwischen weiter ist: dann nur nicht mehr umleiten.
      if (outcome === 'done') await (signal.aborted ? refresh() : done())
      else if (outcome === 'failed') setError(t.passkeyFailed)
    } catch {
      setError(t.passkeyFailed)
    }
  }

  return (
    <>
      <Heading focus={navigatedHere}>{t.signInTitle}</Heading>
      <p>{t.signInIntro}</p>
      {error && error !== t.invalidEmail && error !== t.codeInvalid && <Alert>{error}</Alert>}

      {codeSentTo === null ? (
        <form onSubmit={sendCode} noValidate>
          {pending ? (
            <p>{t.confirmProvider(pending.provider, pending.email)}</p>
          ) : (
            <Field
              label={t.email}
              value={email}
              onChange={setEmail}
              type="email"
              autoComplete={supported ? 'email webauthn' : 'email'}
              required
              maxLength={254}
              error={error === t.invalidEmail ? error : undefined}
              focus={emailFocus}
            />
          )}
          <div className="actions">
            <button type="submit" aria-disabled={busy}>
              {busy ? t.sendingCode : t.sendCode}
            </button>
            {pending && (
              <button type="button" className="link" onClick={otherEmail}>
                {t.otherEmail}
              </button>
            )}
          </div>
        </form>
      ) : (
        <form onSubmit={verify} noValidate>
          {/* Der Hinweis hängt am Codefeld, das den Fokus bekommt: so wird er beim Wechsel vorgelesen. */}
          <Field
            label={t.code}
            value={code}
            onChange={setCode}
            autoComplete="one-time-code"
            inputMode="numeric"
            required
            maxLength={7}
            hint={t.codeSent(codeSentTo)}
            error={error === t.codeInvalid ? error : undefined}
            focus={codeFocus}
          />
          <div className="actions">
            <button type="submit" aria-disabled={busy || code.replace(/\s/g, '').length !== 6}>
              {t.confirmCode}
            </button>
            <button type="button" className="link" onClick={otherEmail}>
              {t.otherEmail}
            </button>
          </div>
        </form>
      )}

      {(supported || providers.length > 0) && (
        <>
          <p className="divider">
            <span>{t.or}</span>
          </p>
          <div className="actions stacked">
            {supported && (
              <button type="button" className="secondary" onClick={passkey}>
                {t.withPasskey}
              </button>
            )}
            {providers.map((p) => (
              <a
                key={p}
                className={`button ${p === 'Google' ? 'google' : p === 'Apple' ? 'apple' : 'secondary'}`}
                href={`/api/online/auth/external/${encodeURIComponent(p)}?returnUrl=${encodeURIComponent(`/buchen/${queryWithoutResult()}${readDraft() ? '#/' : '#/termine'}`)}`}
              >
                {p === 'Google' && <img src={googleG} alt="" width={20} height={20} />}
                {p === 'Apple' ? <AppleButtonImage lang={lang} label={t.withProvider(p)} /> : t.withProvider(p)}
              </a>
            ))}
          </div>
        </>
      )}
    </>
  )
}
