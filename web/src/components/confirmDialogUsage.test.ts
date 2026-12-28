import { readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

const srcDir = join(__dirname, '..')

/** Bausteine, die `showModal()` selbst aufrufen dürfen: die Rückfrage und das vergrößerte Bild im Handbuch (keine Rückfrage). */
const ownDialogs = ['components/ConfirmDialog.tsx', 'help/ZoomableImage.tsx']

/** Quelltexte der Oberfläche ohne Tests, den Testersatz und die Bausteine mit eigenem `showModal()`. */
function sourceFiles(): string[] {
  return (readdirSync(srcDir, { recursive: true }) as string[])
    .map((p) => p.replaceAll('\\', '/'))
    .filter((p) => /\.(ts|tsx)$/.test(p) && !/\.test\.tsx?$/.test(p) && p !== 'vitest.setup.ts' && !ownDialogs.includes(p))
}

describe('Rückfragen', () => {
  it('Given die Quelltexte When ein Prüftest showModal außerhalb von ConfirmDialog sucht Then gibt es keinen Treffer', () => {
    const hits = sourceFiles().filter((p) => /\bshowModal\b/.test(readFileSync(join(srcDir, p), 'utf8')))

    expect(hits).toEqual([])
  })
})
