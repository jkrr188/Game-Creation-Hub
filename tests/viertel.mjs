// Straßenkampf im Viertel ohne Browser: Klemmstelle Parkauto/Bordstein, neue Autos, Szenen (bau/aufstand.js) und die Merkorte
// der sechs Missionen. Bündelt fixtures/viertel-kern.mjs, weil Kit-Module Bilder und Browser-Pakete über den Bündler ziehen.
import { build } from 'esbuild'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
const t0 = performance.now(), ordner = mkdtempSync(join(tmpdir(), 'viertel-')), aus = join(ordner, 'kern.mjs')
let fail = 1
try {
  await build({ entryPoints: [fileURLToPath(new URL('fixtures/viertel-kern.mjs', import.meta.url))], bundle: true, format: 'esm', platform: 'node', outfile: aus, logLevel: 'error', banner: { js: "import { createRequire as __cr } from 'node:module'; const require = __cr(import.meta.url);" } })
  fail = (await import(pathToFileURL(aus).href)).default
} finally { rmSync(ordner, { recursive: true, force: true }) }
console.log(fail ? `FEHLER (${fail})` : 'ALLES OK', `– ${((performance.now() - t0) / 1000).toFixed(1)} s`)
process.exit(fail ? 1 : 0)
