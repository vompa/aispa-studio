import { useEffect, useState, type ReactNode } from 'react'
import { api } from './api'
import { useT } from './i18n'
import { useRoute } from './router'
import { useSession } from './session'
import { MAIL_LINK } from './spa'

/** Nur https-Adressen werden zum Link; alles andere gilt wie „nicht eingetragen“. */
const httpsOnly = (url: string | null | undefined) => (url && /^https:\/\//i.test(url) ? url : null)

function NewTabLink({ url, children }: { url: string; children: ReactNode }) {
  const { t } = useT()
  return (
    <a href={url} target="_blank" rel="noopener noreferrer">
      {children}
      <span className="visually-hidden"> ({t.newTab})</span>
    </a>
  )
}

/**
 * Link im Fuß auf die Erklärung des Spas, das gerade gilt. Das wechselt mit der Anmeldung und mit Links aus Mails (spa.ts);
 * dann wird neu geladen, der alte Link verschwindet sofort und eine verspätete Antwort zählt nicht.
 */
export function PrivacyFooterLink() {
  const { t } = useT()
  const { session } = useSession()
  useRoute() // Bei jedem Seitenwechsel neu zeichnen, damit der Schlüssel zur Adresse passt.
  const key = session === undefined ? null : `${MAIL_LINK.test(window.location.hash)} ${session?.email ?? ''}`
  const [loaded, setLoaded] = useState<{ key: string; url: string | null } | null>(null)
  useEffect(() => {
    if (key === null) return
    let current = true
    api.GET('/api/online/imprint').then(
      ({ data }) => current && setLoaded({ key, url: httpsOnly(data?.privacyUrl) }),
      () => current && setLoaded({ key, url: null }),
    )
    return () => {
      current = false
    }
  }, [key])
  const url = loaded?.key === key ? loaded?.url : null
  return url ? <NewTabLink url={url}>{t.navPrivacy}</NewTabLink> : null
}

/**
 * Text neben dem Häkchen. `url` ist die Adresse aus dem Standort, an dem gebucht wird. Mit Adresse steht in `notice` an der Stelle
 * `{link}` der Link zum Datenschutzhinweis; ohne Adresse gilt `plain`, denn dann hat der Gast keinen Hinweis lesen können.
 * Ein Klick auf den Link im `label` schaltet das Häkchen nicht um.
 */
export function PrivacyText({ url, notice, plain }: { url: string | null | undefined; notice: string; plain: string }) {
  const { t } = useT()
  const link = httpsOnly(url)
  if (!link) return plain
  const [before, after] = notice.split('{link}')
  return (
    <>
      {before}
      <NewTabLink url={link}>{t.privacyLink}</NewTabLink>
      {after}
    </>
  )
}
