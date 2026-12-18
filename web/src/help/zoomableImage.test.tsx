import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { ZoomableImage } from './ZoomableImage'

function renderImage() {
  render(<ZoomableImage url="/bild.png" alt="Kalender mit einem Termin" size={{ width: 1440, height: 900 }} />)
  return screen.getByRole('button', { name: 'Bild vergrößern: Kalender mit einem Termin' })
}

describe('ZoomableImage', () => {
  afterEach(() => cleanup())

  it('öffnet das Bild im Dialog und schließt es mit Esc, der Fokus kehrt zum Auslöser zurück', () => {
    const trigger = renderImage()
    expect(screen.queryByRole('dialog')).toBeNull()

    trigger.focus()
    fireEvent.click(trigger)
    const dialog = screen.getByRole('dialog', { name: 'Kalender mit einem Termin' })
    expect(dialog.hasAttribute('open')).toBe(true)

    fireEvent.keyDown(document, { key: 'Escape' })
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(document.activeElement).toBe(trigger)
  })

  it('schaltet per Klick auf das Bild zwischen eingepasst und Originalgröße', () => {
    fireEvent.click(renderImage())
    const toggle = screen.getByRole('button', { name: 'Originalgröße anzeigen' })
    expect(toggle.getAttribute('aria-pressed')).toBe('false')

    fireEvent.click(toggle)
    expect(toggle.getAttribute('aria-pressed')).toBe('true')
    expect(toggle.closest('dialog')?.querySelector('img')?.classList.contains('help-zoom-dialog__img--full')).toBe(true)
  })

  it('schließt per Schließen-Knopf und per Klick auf den Hintergrund', () => {
    fireEvent.click(renderImage())
    fireEvent.click(screen.getByRole('button', { name: 'Schließen' }))
    expect(screen.queryByRole('dialog')).toBeNull()

    fireEvent.click(screen.getByRole('button', { name: /Bild vergrößern/ }))
    fireEvent.click(screen.getByRole('dialog'))
    expect(screen.queryByRole('dialog')).toBeNull()
  })
})
