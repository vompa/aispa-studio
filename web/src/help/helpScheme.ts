import { readHelpUrl } from './helpUrl'

declare global {
  interface Window {
    /** Die Windows-App ruft sie beim Wechsel des Farbschemas auf: `hell`, `dunkel` oder leer (wie das System). */
    aispaHelpScheme?: (scheme: string) => void
  }
}

/**
 * Stellt die Hilfe auf das Farbschema der Windows-App (ADR 0079, Nachtrag): `data-scheme` am Wurzelelement hat in `index.css`
 * Vorrang vor `prefers-color-scheme`. Der Adressparameter `schema` bleibt dabei erhalten, damit ein Neuladen dasselbe Schema zeigt.
 */
export function applyHelpScheme(scheme: string | null | undefined): void {
  const value = scheme === 'hell' ? 'light' : scheme === 'dunkel' ? 'dark' : undefined
  const root = document.documentElement
  if (value) root.dataset.scheme = value
  else delete root.dataset.scheme

  const url = new URL(window.location.href)
  if (scheme === 'hell' || scheme === 'dunkel') url.searchParams.set('schema', scheme)
  else url.searchParams.delete('schema')
  window.history.replaceState(window.history.state, '', url)
}

/** Übernimmt das Schema aus der Adresse, bevor die Seite zeichnet, und macht den Wechsel zur Laufzeit erreichbar. */
export function installHelpScheme(): void {
  applyHelpScheme(readHelpUrl(window.location.search).scheme)
  window.aispaHelpScheme = applyHelpScheme
}
