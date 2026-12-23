import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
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

  it('gibt Esc nicht an die umgebende Hilfe-Leiste weiter, die sonst das ganze Thema schließt', () => {
    const outerKeyDown = vi.fn()
    render(
      <div onKeyDown={outerKeyDown}>
        <ZoomableImage url="/bild.png" alt="Kalender mit einem Termin" size={{ width: 1440, height: 900 }} />
      </div>,
    )
    fireEvent.click(screen.getByRole('button', { name: 'Bild vergrößern: Kalender mit einem Termin' }))

    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })
    expect(outerKeyDown).not.toHaveBeenCalled()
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
