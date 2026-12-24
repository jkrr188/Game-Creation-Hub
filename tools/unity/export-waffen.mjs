// Waffen, Hände und Ärmel des Shooter-Baukastens als Netze für Unity (nach Änderungen an src/kit/foot/{guns,haende}.js neu laufen lassen):
//   node tools/unity/export-waffen.mjs
import { build } from 'esbuild'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'

process.env.WAFFEN_ZIEL ||= fileURLToPath(new URL('../../unity/GameCreationHub/Assets/Basis/Kampf/Modelle/', import.meta.url))
// Der Baukasten malt kleine Bilder auf Leinwände; hier zählen nur die Netze, also genügt eine Attrappe
const attrappe = () => new Proxy(function () {}, {
  get: (_, k) => (k === 'data' ? new Uint8ClampedArray(4 * 512 * 512) : k === Symbol.toPrimitive ? () => 0 : attrappe()), set: () => true, apply: () => attrappe(),
})
globalThis.document ||= { createElement: () => ({ width: 1, height: 1, getContext: attrappe }) }
const ordner = mkdtempSync(join(tmpdir(), 'waffen-')), aus = join(ordner, 'kern.mjs')
try {
  await build({
    entryPoints: [fileURLToPath(new URL('waffen-kern.mjs', import.meta.url))], bundle: true, format: 'esm', platform: 'node', outfile: aus, logLevel: 'error',
    banner: { js: "import { createRequire as __cr } from 'node:module'; const require = __cr(import.meta.url);" },
  })
  await import(pathToFileURL(aus).href)
} finally { rmSync(ordner, { recursive: true, force: true }) }
