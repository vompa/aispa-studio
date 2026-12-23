import { useEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'

type Size = { width: number; height: number } | undefined

/**
 * Handbuchbild, das ein Klick im selben Fenster vergrößert (natives modales `<dialog>`, wie `ConfirmDialog`): zuerst eingepasst,
 * ein Klick auf das Bild schaltet auf Originalgröße (der Dialog scrollt dann), Esc, „Schließen“ und der Hintergrund schließen.
 * Der Dialog hängt am `body`, damit die Stile der Hilfe-Ansicht nicht auf sein Bild wirken. Beim Schließen geht der Fokus zum Auslöser.
 */
export function ZoomableImage({ url, alt, size }: { url: string; alt: string; size: Size }) {
  const [open, setOpen] = useState(false)
  const triggerRef = useRef<HTMLButtonElement>(null)

  const wasOpen = useRef(false)

  // Erst nach dem Entfernen des Dialogs: solange er modal offen ist, ist der Rest der Seite inert und nimmt keinen Fokus.
  useEffect(() => {
    if (!open && wasOpen.current) triggerRef.current?.focus()
    wasOpen.current = open
  }, [open])

  return (
    <>
      <button type="button" className="help-zoom" aria-label={`Bild vergrößern: ${alt}`} onClick={() => setOpen(true)} ref={triggerRef}>
        <img src={url} alt={alt} loading="lazy" {...size} />
      </button>
      {open && createPortal(<ZoomDialog url={url} alt={alt} onClose={() => setOpen(false)} />, document.body)}
    </>
  )
}

function ZoomDialog({ url, alt, onClose }: { url: string; alt: string; onClose: () => void }) {
  const ref = useRef<HTMLDialogElement>(null)
  const [full, setFull] = useState(false)

  useEffect(() => {
    // StrictMode führt den Effekt doppelt aus: der zweite Lauf trifft den schon offenen Dialog.
    if (ref.current && !ref.current.open) ref.current.showModal()
  }, [])

  return (
    <dialog
      ref={ref}
      className="help-zoom-dialog"
      aria-label={alt}
      onClose={onClose}
      onKeyDown={(e) => {
        // React reicht Ereignisse durch das Portal weiter: Esc schließt nur das Bild, nicht auch die Hilfe-Leiste darum.
        if (e.key === 'Escape') e.stopPropagation()
      }}
      onClick={(e) => {
        if (e.target === e.currentTarget) onClose()
      }}
    >
      <div className="help-zoom-dialog__bar">
        <p>{alt}</p>
        <button type="button" className="help-zoom-dialog__close" onClick={onClose}>
          Schließen
        </button>
      </div>
      <div className="help-zoom-dialog__scroll">
        <button
          type="button"
          className={full ? 'help-zoom-dialog__toggle help-zoom-dialog__toggle--full' : 'help-zoom-dialog__toggle'}
          aria-label="Originalgröße anzeigen"
          aria-pressed={full}
          onClick={() => setFull(!full)}
        >
          <img src={url} alt="" className={full ? 'help-zoom-dialog__img help-zoom-dialog__img--full' : 'help-zoom-dialog__img'} />
        </button>
      </div>
    </dialog>
  )
}
