// Motocross → Daten für das Unity-Projekt (unity/GameCreationHub/Assets/Daten/motocross/).
//   node tools/unity/export-motocross.mjs            schreibt die Dateien
//   node tools/unity/export-motocross.mjs --pruefen  meldet nur, ob sie noch zum Browser-Spiel passen (Exit 1 = veraltet)
import { build } from 'esbuild'
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'

export const ZIEL = fileURLToPath(new URL('../../unity/GameCreationHub/Assets/Daten/motocross/', import.meta.url))

/** → { 'strecke.json': {…}, 'gelaende-hoehe.bytes': Buffer, … } */
export async function exportiere() {
  const ordner = mkdtempSync(join(tmpdir(), 'unity-')), aus = join(ordner, 'kern.mjs')
  try {
    await build({ entryPoints: [fileURLToPath(new URL('motocross-kern.mjs', import.meta.url))], bundle: true, format: 'esm', platform: 'node', outfile: aus, logLevel: 'error', banner: { js: "import { createRequire as __cr } from 'node:module'; const require = __cr(import.meta.url);" } })
    return (await import(pathToFileURL(aus).href)).default()
  } finally { rmSync(ordner, { recursive: true, force: true }) }
}
const inhalt = (d) => Buffer.isBuffer(d) ? d : Buffer.from(JSON.stringify(d, null, 1) + '\n')
export const veraltet = (dateien) => Object.entries(dateien).filter(([name, d]) => { try { return !readFileSync(join(ZIEL, name)).equals(inhalt(d)) } catch { return true } }).map(([name]) => name)

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const dateien = await exportiere()
  if (process.argv.includes('--pruefen')) {
    const alt = veraltet(dateien)
    console.log(alt.length ? `Veraltet: ${alt.join(', ')} → node tools/unity/export-motocross.mjs` : 'Unity-Daten passen zum Browser-Spiel')
    process.exit(alt.length ? 1 : 0)
  }
  mkdirSync(ZIEL, { recursive: true })
  for (const [name, d] of Object.entries(dateien)) writeFileSync(join(ZIEL, name), inhalt(d))
  const s = dateien['strecke.json'], g = s.gelaende
  console.log(`${Object.keys(dateien).length} Dateien: ${s.laenge} m Runde, ${s.hindernisse.length} Hindernisse, Gelände ${g.spalten} × ${g.zeilen} (${g.raster} m), Höhe ${g.tiefste} bis ${g.hoechste} m`)
}
