import { lazy, Suspense } from 'react'
import { RetryAlert, Status } from './components'
import { useT } from './i18n'
import { useSession } from './session'

// Nachgeladen, damit der Kundenbereich unter seiner Größengrenze bleibt: die Anmeldewege und die Gutscheinseiten.
const load = (name: 'SignInMethods' | 'ContactAddress') =>
  lazy(() =>
    import('./SignInMethods').then(
      (m) => ({ default: m[name] }),
      // Ohne Netz oder nach einem neuen Stand am Server: Meldung statt leerer Seite.
      () => ({ default: LoadFailed }),
    ),
  )
const Methods = load('SignInMethods')
const Address = load('ContactAddress')

function LoadFailed() {
  const { t } = useT()
  return <RetryAlert onRetry={() => window.location.reload()}>{t.signInMethodsFailed}</RetryAlert>
}

/** Ein Funkloch ist oft gleich vorbei: ein zweiter Versuch, dann die Meldung. */
const vouchers = () => import('./Vouchers').catch(() => import('./Vouchers'))
const Shop = lazy(() =>
  vouchers().then(
    (m) => ({ default: m.VoucherShopPage }),
    () => ({ default: PageFailed }),
  ),
)
const Order = lazy(() =>
  vouchers().then(
    (m) => ({ default: m.VoucherOrderPage }),
    () => ({ default: PageFailed }),
  ),
)

function PageFailed() {
  const { t } = useT()
  return <RetryAlert onRetry={() => window.location.reload()}>{t.errorOffline}</RetryAlert>
}

export function VoucherShopRoute(props: { navigatedHere: boolean }) {
  return (
    <Suspense fallback={<Loading />}>
      <Shop {...props} />
    </Suspense>
  )
}

export function VoucherOrderRoute(props: { token: string; navigatedHere: boolean }) {
  return (
    <Suspense fallback={<Loading />}>
      <Order {...props} />
    </Suspense>
  )
}

function Loading() {
  const { t } = useT()
  return <Status>{t.loading}</Status>
}

export function SignInMethods() {
  return (
    <Suspense fallback={<Loading />}>
      <Methods />
    </Suspense>
  )
}

export function ContactAddress() {
  const { session } = useSession()
  return session?.needsContactAddress ? (
    <Suspense fallback={<Loading />}>
      <Address />
    </Suspense>
  ) : null
}
