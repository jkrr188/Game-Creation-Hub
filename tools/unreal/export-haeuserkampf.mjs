// Häuserkampf → Daten für das Unreal-Projekt (unreal/Spielwerk/Daten/haeuserkampf/*.json, Maße in cm, Achsen wie in Unreal).
//   node tools/unreal/export-haeuserkampf.mjs            schreibt die Dateien
//   node tools/unreal/export-haeuserkampf.mjs --pruefen  meldet nur, ob sie noch zum Browser-Spiel passen (Exit 1 = veraltet)
import { build } from 'esbuild'
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'

export const ZIEL = fileURLToPath(new URL('../../unreal/Spielwerk/Daten/haeuserkampf/', import.meta.url))

/** → { 'strasse-m1.json': {…}, … } */
export async function exportiere() {
  const ordner = mkdtempSync(join(tmpdir(), 'unreal-')), aus = join(ordner, 'kern.mjs')
  try {
    await build({ entryPoints: [fileURLToPath(new URL('haeuserkampf-kern.mjs', import.meta.url))], bundle: true, format: 'esm', platform: 'node', outfile: aus, logLevel: 'error', banner: { js: "import { createRequire as __cr } from 'node:module'; const require = __cr(import.meta.url);" } })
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
    console.log(alt.length ? `Veraltet: ${alt.join(', ')} → node tools/unreal/export-haeuserkampf.mjs` : 'Unreal-Daten passen zum Browser-Spiel')
    process.exit(alt.length ? 1 : 0)
  }
  mkdirSync(ZIEL, { recursive: true })
  for (const [name, d] of Object.entries(dateien)) writeFileSync(join(ZIEL, name), alsText(d))
  const s = dateien['strasse-m1.json']
  console.log(`${Object.keys(dateien).length} Dateien: ${s.haeuser.length} Häuser, ${s.autos.length} Autos, ${s.deckung.length} Deckungen, ${s.gegner.length} Gegner, ${s.laternen.length} Laternen`)
}
