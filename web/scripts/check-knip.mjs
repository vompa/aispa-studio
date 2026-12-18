// Prüft den Bericht von knip gegen die Baseline `knip-baseline.json`: Ein Fund, der dort nicht steht, ist ein Fehler, ebenso ein Eintrag,
// den knip nicht mehr findet. So bleibt der Altbestand stehen, ohne dass neuer unbenutzter Code dazukommt, und die Liste kann nur schrumpfen.
// Aufruf: node scripts/check-knip.mjs            prüft
//         node scripts/check-knip.mjs --update   schreibt die Baseline neu
import { spawnSync } from 'node:child_process'
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = join(import.meta.dirname, '..')
const baselineFile = join(root, 'knip-baseline.json')

/** Jeder Fund als `Art|Datei|Name`, sortiert; ohne Zeile, damit verschobener Code kein neuer Fund ist. */
export function findingKeys(report) {
  const keys = new Set()
  for (const issue of report.issues) {
    for (const [kind, items] of Object.entries(issue)) {
      if (!Array.isArray(items)) continue
      for (const item of items) keys.add(`${kind}|${issue.file}|${nameOf(item)}`)
    }
  }
  return [...keys].sort()
}

/** Duplikate kommen als Liste; Enum- und Namespace-Einträge tragen den Namen ihres Elterntyps. */
function nameOf(item) {
  if (Array.isArray(item)) return item.map(nameOf).join(',')
  return item.namespace ? `${item.namespace}.${item.name}` : item.name
}

/** Was gegenüber der Baseline dazugekommen und was weggefallen ist. */
export function compareFindings(baseline, current) {
  return {
    added: current.filter((key) => !baseline.includes(key)),
    removed: baseline.filter((key) => !current.includes(key)),
  }
}

function runKnip() {
  const knip = join(root, 'node_modules', 'knip', 'bin', 'knip.js')
  const result = spawnSync(process.execPath, [knip, '--reporter', 'json'], { cwd: root, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 })
  if (result.error) throw result.error
  try {
    return JSON.parse(result.stdout)
  } catch {
    throw new Error(`knip hat keinen lesbaren Bericht geliefert (Exitcode ${result.status}):\n${result.stderr || result.stdout}`)
  }
}

function main() {
  const current = findingKeys(runKnip())
  if (process.argv.includes('--update')) {
    writeFileSync(baselineFile, `${JSON.stringify(current, null, 2)}\n`)
    console.log(`Baseline mit ${current.length} Funden geschrieben.`)
    return
  }

  const { added, removed } = compareFindings(JSON.parse(readFileSync(baselineFile, 'utf8')), current)
  for (const key of added) console.error(`Neuer Fund: ${key.replaceAll('|', ' · ')}`)
  for (const key of removed) console.error(`Nicht mehr gefunden: ${key.replaceAll('|', ' · ')}`)
  if (added.length > 0) console.error('\nNeuen unbenutzten Code entfernen oder den Export zurücknehmen.')
  if (removed.length > 0) console.error('\nBaseline verkleinern: npm run knip:baseline, und die Datei committen.')
  if (added.length + removed.length > 0) process.exit(1)
  console.log(`knip: keine neuen Funde (${current.length} in der Baseline).`)
}

if (process.argv[1] === fileURLToPath(import.meta.url)) main()
