import { useCallback, useEffect, useRef, useState } from 'react'
import { api, isMailUnavailable, type CustomerSignInLinks } from './api'
import { Alert, Field, RetryAlert, Status } from './components'
import { useT } from './i18n'
import { useSession } from './session'

/** Ergebnis der Rückkehr von Google/Apple (`?verknuepfung=…`); es gilt nur für diesen Aufruf. */
function takeResult() {
  const params = new URLSearchParams(window.location.search)
  const result = params.get('verknuepfung')
  if (!result) return null
  params.delete('verknuepfung')
  const query = params.toString()
  window.history.replaceState(null, '', window.location.pathname + (query && `?${query}`) + window.location.hash)
  return result
}

/** Adresse dieser Seite ohne das Ergebnis, als Ziel nach dem Anbieter (mit `?spa=…`). */
function returnUrl() {
  const params = new URLSearchParams(window.location.search)
  params.delete('verknuepfung')
  const query = params.toString()
  return `/buchen/${query && `?${query}`}#/termine`
}

type Answer = { response: Response; error?: unknown }

/** Code anfordern und eingeben: dieselben Schritte und Meldungen für Verbinden, Lösen und die eigene Adresse. */
function CodeStep({
  sentTo,
  send,
  confirm,
  onDone,
  onGone,
  onCancel,
  alreadySent = false,
  conflict,
}: {
  sentTo: string
  send?: () => Promise<Answer>
  confirm: (code: string) => Promise<Answer>
  onDone: () => Promise<void> | void
  /** Der Zwischenstand beim Anbieter ist abgelaufen. */
  onGone?: () => void
  onCancel?: () => void
  /** Der Code ist schon unterwegs: gleich das Eingabefeld. */
  alreadySent?: boolean
  /** Meldung, wenn der Server mit 409 ablehnt. */
  conflict?: string
}) {
  const { t } = useT()
  const [sent, setSent] = useState(alreadySent)
  const [code, setCode] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [focus, setFocus] = useState(1)

  async function run(action: () => Promise<void>) {
    if (busy) return
    setError(null)
    setBusy(true)
    try {
      await action()
    } catch {
      setError(t.errorOffline)
    } finally {
      setBusy(false)
    }
  }

  const request = () =>
    run(async () => {
      const { response, error } = await send!()
      if (response.ok) setSent(true)
      else if (response.status === 429) setError(t.tooManyRequests)
      else setError(isMailUnavailable(error) ? t.codeNoMail : t.errorGeneric)
    })

  function submit(event: React.FormEvent) {
    event.preventDefault()
    const digits = code.replace(/\s/g, '')
    if (digits.length !== 6) return
    void run(async () => {
      const { response } = await confirm(digits)
      if (response.ok) await onDone()
      else if (response.status === 429) setError(t.tooManyRequests)
      else if (response.status === 404 && onGone) onGone()
      else if (response.status === 409) setError(conflict ?? t.errorGeneric)
      else {
        setError(t.codeInvalid)
        setFocus((n) => n + 1)
      }
    })
  }

  return (
    <form onSubmit={submit} noValidate>
      {error && error !== t.codeInvalid && <Alert>{error}</Alert>}
      {sent && (
        <Field
          label={t.code}
          value={code}
          onChange={setCode}
          autoComplete="one-time-code"
          inputMode="numeric"
          required
          maxLength={7}
          hint={t.codeSent(sentTo)}
          error={error === t.codeInvalid ? error : undefined}
          focus={focus}
        />
      )}
      <div className="actions">
        {sent ? (
          <button type="submit" aria-disabled={busy || code.replace(/\s/g, '').length !== 6}>
            {t.confirmChange}
          </button>
        ) : (
          <button type="button" aria-disabled={busy} onClick={request}>
            {busy ? t.sendingCode : t.sendCode}
          </button>
        )}
        {onCancel && (
          <button type="button" className="link" onClick={onCancel}>
            {t.back}
          </button>
        )}
      </div>
    </form>
  )
}

/** Abschnitt „Anmeldung“ im Kundenkonto: je eingerichtetem Anbieter verbunden oder nicht. */
export function SignInMethods() {
  const { t, lang } = useT()
  const { session } = useSession()
  const [links, setLinks] = useState<CustomerSignInLinks | null | undefined>(undefined)
  const [result, setResult] = useState(takeResult)
  const [removing, setRemoving] = useState<string | null>(null)
  const [done, setDone] = useState<string | null>(null)
  const [gone, setGone] = useState(false)

  const load = useCallback(
    () =>
      api.GET('/api/online/auth/links').then(
        ({ data }) => setLinks(data ?? null),
        () => setLinks(null),
      ),
    [],
  )
  useEffect(() => {
    void load()
  }, [load])

  // Nach der Rückkehr vom Anbieter einmal zum Abschnitt, sobald er steht.
  const heading = useRef<HTMLHeadingElement>(null)
  const returnedOnce = useRef(result !== null)
  useEffect(() => {
    if (returnedOnce.current && heading.current) {
      returnedOnce.current = false
      heading.current.focus()
    }
  }, [links])

  if (links === undefined) return <Status>{t.loading}</Status>
  if (links === null) {
    return (
      <RetryAlert
        onRetry={() => {
          setLinks(undefined)
          void load()
        }}
      >
        {t.signInMethodsFailed}
      </RetryAlert>
    )
  }
  if (links.providers.length === 0 || !session) return null

  const returned =
    result === 'abgebrochen'
      ? t.linkCancelled
      : result === 'vergeben'
        ? t.linkTaken
        : result === 'schon'
          ? t.linkAlready
          : result === 'fehlgeschlagen' || gone
            ? t.linkFailed
            : null
  const pending = links.pending

  return (
    <section aria-labelledby="signin-methods">
      <h2 id="signin-methods" tabIndex={-1} ref={heading}>
        {t.signInMethodsTitle}
      </h2>
      <p>{t.signInMethodsIntro}</p>
      {returned && <Alert>{returned}</Alert>}
      {done && (
        <Status tone="success" focus>
          {done}
        </Status>
      )}
      {pending ? (
        <>
          <p>{t.linkPending(pending.provider, pending.email)}</p>
          <CodeStep
            sentTo={session.email}
            send={() => api.POST('/api/online/auth/links/code', { body: { language: lang } })}
            confirm={(code) => api.POST('/api/online/auth/links/confirm', { body: { code, language: lang } })}
            conflict={t.linkTaken}
            onDone={async () => {
              setResult(null)
              setDone(t.linkAdded(pending.provider))
              await load()
            }}
            onGone={() => {
              setGone(true)
              void load()
            }}
          />
        </>
      ) : null}
      <ul className="signin-methods">
        {links.providers.map(({ provider, linked }) => (
          <li key={provider}>
            <p>
              <strong>{provider}</strong>: {linked ? t.linked : t.notLinked}
            </p>
            {!linked && pending?.provider !== provider && (
              <a
                className="button secondary"
                href={`/api/online/auth/links/${encodeURIComponent(provider)}?returnUrl=${encodeURIComponent(returnUrl())}`}
              >
                {t.connectProvider(provider)}
              </a>
            )}
            {linked && removing !== provider && (
              <button
                type="button"
                className="secondary"
                onClick={() => {
                  setResult(null)
                  setGone(false)
                  setDone(null)
                  setRemoving(provider)
                }}
              >
                {t.removeProvider(provider)}
              </button>
            )}
            {linked && removing === provider && (
              <>
                <p>{t.removeExplain(provider)}</p>
                <CodeStep
                  sentTo={session.email}
                  send={() => api.POST('/api/online/auth/links/code', { body: { language: lang } })}
                  confirm={(code) =>
                    api.POST('/api/online/auth/links/{provider}/remove', {
                      params: { path: { provider } },
                      body: { code, language: lang },
                    })
                  }
                  onDone={async () => {
                    setRemoving(null)
                    setDone(t.linkRemoved(provider))
                    await load()
                  }}
                  onCancel={() => setRemoving(null)}
                />
              </>
            )}
          </li>
        ))}
      </ul>
    </section>
  )
}

/** Freiwillig: eine eigene Adresse statt Apples verborgener. Bleibt sie verborgen, gehen die Mails weiter über Apple. */
export function ContactAddress() {
  const { t, lang } = useT()
  const { session, refresh } = useSession()
  const [email, setEmail] = useState('')
  const [chosen, setChosen] = useState<string | null>(null)
  // Erst der Code an die verborgene Adresse, dann der an die eigene.
  const [second, setSecond] = useState(false)
  const [error, setError] = useState<string | null>(null)

  if (!session?.needsContactAddress) return null

  function restart() {
    setChosen(null)
    setSecond(false)
  }

  function choose(event: React.FormEvent) {
    event.preventDefault()
    const address = email.trim()
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(address) || /@(privaterelay\.appleid|private\.icloud)\.com$/i.test(address)) {
      return setError(t.invalidEmail)
    }
    setError(null)
    setChosen(address)
  }

  return (
    <section aria-labelledby="contact-address">
      <h2 id="contact-address">{t.contactTitle}</h2>
      <p>{t.contactExplain(session.email)}</p>
      {chosen === null ? (
        <form onSubmit={choose} noValidate>
          <Field
            label={t.email}
            value={email}
            onChange={setEmail}
            type="email"
            autoComplete="email"
            maxLength={254}
            error={error ?? undefined}
          />
          <div className="actions">
            <button type="submit" className="secondary">
              {t.contactUse}
            </button>
          </div>
        </form>
      ) : second ? (
        <CodeStep
          key="new"
          alreadySent
          sentTo={chosen}
          confirm={(code) => api.POST('/api/online/auth/contact-address', { body: { email: chosen, code, language: lang } })}
          conflict={t.contactRefused}
          onDone={refresh}
          onCancel={restart}
        />
      ) : (
        <>
          <p>{t.contactFirst}</p>
          <CodeStep
            key="current"
            sentTo={session.email}
            send={() => api.POST('/api/online/auth/contact-address/current-code', { body: { language: lang } })}
            confirm={(currentCode) =>
              api.POST('/api/online/auth/contact-address/code', { body: { email: chosen, currentCode, language: lang } })
            }
            onDone={() => setSecond(true)}
            onCancel={restart}
          />
        </>
      )}
    </section>
  )
}
