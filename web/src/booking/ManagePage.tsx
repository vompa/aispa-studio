import { useEffect, useState } from 'react'
import { api, type OnlineAppointment } from './api'
import { Alert, Heading, Status } from './components'
import { useNotice } from './notice'
import { useT } from './i18n'
import { CardGuaranteeBox } from './CardGuarantee'
import { DepositBox } from './Deposit'
import { AppointmentCard } from './MyAppointmentsPage'
import { fullUrl, href } from './router'

/** Termin über den Link aus der Bestätigungsmail: ansehen und stornieren, ohne Konto. */
export function ManagePage({ token: linkToken, navigatedHere }: { token: string; navigatedHere: boolean }) {
  const { t } = useT()
  const [appointment, setAppointment] = useState<OnlineAppointment | null | undefined>(undefined)
  const [message, setMessage] = useNotice()
  // Beim Verschieben gibt es einen neuen Link; der alte kann vor dem neuen Termin ablaufen.
  const [token, setToken] = useState(linkToken)
  const [keepLink, setKeepLink] = useState(false)
  const manageUrl = fullUrl({ page: 'manage', token })

  useEffect(() => {
    api.GET('/api/online/bookings/{token}', { params: { path: { token: linkToken } } }).then(
      ({ data }) => setAppointment(data ?? null),
      () => setAppointment(null),
    )
  }, [linkToken])

  return (
    <>
      <Heading focus={navigatedHere}>{t.manageBooking}</Heading>
      {appointment === undefined && <Status>{t.loading}</Status>}
      {appointment === null && <Alert>{t.linkInvalid}</Alert>}
      {message && (
        <Status tone="success" focus key={message.n}>
          {message.text}
        </Status>
      )}
      {keepLink && (
        <>
          <p>{t.keepLink}</p>
          <p>
            <a href={manageUrl}>{manageUrl}</a>
          </p>
        </>
      )}
      {appointment && (
        <>
          <AppointmentCard
            appointment={appointment}
            cancel={(acceptFee) => api.POST('/api/online/bookings/{token}/cancel', { params: { path: { token }, query: { acceptFee } } })}
            calendarUrl={`/api/online/bookings/${encodeURIComponent(token)}/calendar.ics`}
            onCancelled={(a) => {
              setAppointment(a)
              setKeepLink(false)
              setMessage(t.cancelDone(a.mailSent))
            }}
            attend={() => api.POST('/api/online/bookings/{token}/confirm', { params: { path: { token } } })}
            onAttended={(a) => {
              setAppointment(a)
              setMessage(t.attendDone)
            }}
            late={(minutes) => api.POST('/api/online/bookings/{token}/late', { params: { path: { token } }, body: { minutes } })}
            onLate={(a, minutes) => {
              setAppointment(a)
              setMessage(minutes === 0 ? t.lateWithdrawn : t.lateDone)
            }}
            move={(start) => api.POST('/api/online/bookings/{token}/move', { params: { path: { token } }, body: { start } })}
            onMoved={(a) => {
              setAppointment(a)
              if (a.manageToken) {
                setToken(a.manageToken)
                // Ohne hashchange: Die Seite soll nicht neu laden und der Fokus bei der Meldung bleiben.
                window.history.replaceState(null, '', href({ page: 'manage', token: a.manageToken }))
              }
              setKeepLink(a.mailSent === false)
              setMessage(t.moveDone(a.mailSent))
            }}
          />
          <CardGuaranteeBox
            appointment={appointment}
            onChange={setAppointment}
            reload={() => api.GET('/api/online/bookings/{token}', { params: { path: { token } } })}
            test={(saved) => api.POST('/api/online/bookings/{token}/card/test', { params: { path: { token } }, body: { saved } })}
            retry={() => api.POST('/api/online/bookings/{token}/card/retry', { params: { path: { token } } })}
            accept={() => api.POST('/api/online/bookings/{token}/card/accept', { params: { path: { token } } })}
          />
          <DepositBox
            appointment={appointment}
            onChange={setAppointment}
            reload={() => api.GET('/api/online/bookings/{token}', { params: { path: { token } } })}
            test={(paid) => api.POST('/api/online/bookings/{token}/deposit/test', { params: { path: { token } }, body: { paid } })}
            retry={() => api.POST('/api/online/bookings/{token}/deposit/retry', { params: { path: { token } } })}
          />
        </>
      )}
      <p>
        <a href={href({ page: 'book' })}>{t.bookAnother}</a>
      </p>
    </>
  )
}
