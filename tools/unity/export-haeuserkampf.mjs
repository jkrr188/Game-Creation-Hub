// Häuserkampf → Daten für das Unity-Projekt (unity/GameCreationHub/Assets/Daten/haeuserkampf/*.json, Meter, Achsen wie in Unity).
//   node tools/unity/export-haeuserkampf.mjs            schreibt die Dateien
//   node tools/unity/export-haeuserkampf.mjs --pruefen  meldet nur, ob sie noch zum Browser-Spiel passen (Exit 1 = veraltet)
import { build } from 'esbuild'
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'

export const ZIEL = fileURLToPath(new URL('../../unity/GameCreationHub/Assets/Daten/haeuserkampf/', import.meta.url))

/** einrichten.js bekommt statt der Möbel deren Aufnahme: sonst käme nur ein Klumpen Dreiecke heraus, nicht „Sofa steht hier“ */
const moebelMitschreiben = {
  name: 'moebel-aufnahme',
  setup(b) {
    b.onResolve({ filter: /\/moebel\.js$/ }, (a) => (a.importer.endsWith('/einrichten.js') ? { path: fileURLToPath(new URL('moebel-aufnahme.mjs', import.meta.url)) } : null))
  },
}

/** → { 'strasse-m1.json': {…}, … } */
export async function exportiere() {
  const ordner = mkdtempSync(join(tmpdir(), 'unity-')), aus = join(ordner, 'kern.mjs')
  try {
    await build({ entryPoints: [fileURLToPath(new URL('haeuserkampf-kern.mjs', import.meta.url))], bundle: true, format: 'esm', platform: 'node', outfile: aus, plugins: [moebelMitschreiben], logLevel: 'error', banner: { js: "import { createRequire as __cr } from 'node:module'; const require = __cr(import.meta.url);" } })
    return (await import(pathToFileURL(aus).href)).default()
  } finally { rmSync(ordner, { recursive: true, force: true }) }
}
export const alsText = (daten) => JSON.stringify(daten, null, 1) + '\n'
export function veraltet(dateien) {
  return Object.entries(dateien).filter(([name, d]) => { try { return readFileSync(join(ZIEL, name), 'utf8') !== alsText(d) } catch { return true } }).map(([name]) => name)
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const dateien = await exportiere()
  if (process.argv.includes('--pruefen')) {
    const alt = veraltet(dateien)
    console.log(alt.length ? `Veraltet: ${alt.join(', ')} → node tools/unity/export-haeuserkampf.mjs` : 'Unity-Daten passen zum Browser-Spiel')
    process.exit(alt.length ? 1 : 0)
  }
  mkdirSync(ZIEL, { recursive: true })
  for (const [name, d] of Object.entries(dateien)) writeFileSync(join(ZIEL, name), alsText(d))
  console.log(`${Object.keys(dateien).length} Dateien`)
  for (const [name, s] of Object.entries(dateien)) if (name.startsWith('strasse-')) console.log(`  ${name}: ${s.haeuser.length} Häuser, ${s.autos.length} Autos, ${s.deckung.length} Deckungen, ${s.gegner.length} Gegner, ${s.laternen.length} Laternen, ${s.haeuser.filter((h) => h.innen).length} begehbar, ${Object.keys(s.orte || {}).length} Orte`)
}
