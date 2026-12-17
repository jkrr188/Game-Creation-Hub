// Baut den Hub nach dist/hub: index.html, hub.css, gehashte JS-Chunks (Engine getrennt vom Spiel).
import * as esbuild from 'esbuild'
import { rmSync, mkdirSync, readFileSync, writeFileSync, readdirSync, statSync, renameSync, existsSync } from 'node:fs'
import { join } from 'node:path'

// In einen Nebenordner bauen und erst bei Erfolg tauschen: ein kaputter Bau lässt die alte Vorschau stehen.
const final = 'dist/hub', out = `dist/hub.next-${process.pid}`
rmSync(out, { recursive: true, force: true }); mkdirSync(out, { recursive: true })
const r = await esbuild.build({
  entryPoints: { hub: 'src/hub/main.js' }, bundle: true, splitting: true, format: 'esm', minify: true,
  target: 'es2022', outdir: out, entryNames: '[name].[hash]', chunkNames: 'engine.[hash]', metafile: true,
  legalComments: 'none', logLevel: 'warning',
}).catch(e => { rmSync(out, { recursive: true, force: true }); throw e })
const main = Object.keys(r.metafile.outputs).find(f => /hub\.[A-Z0-9]+\.js$/i.test(f)).split('/').pop()
writeFileSync(join(out, 'index.html'), readFileSync('src/hub/index.html', 'utf8').replace('__MAIN__', './' + main))
writeFileSync(join(out, 'hub.css'), readFileSync('src/hub/hub.css', 'utf8'))
let total = 0
for (const f of readdirSync(out)) { const s = statSync(join(out, f)).size; total += s; console.log(f.padEnd(28), (s / 1024).toFixed(0).padStart(6), 'KB') }
console.log('gesamt', (total / 1048576).toFixed(2), 'MB')
const old = `dist/hub.old-${process.pid}`
if (existsSync(final)) renameSync(final, old)
renameSync(out, final)
rmSync(old, { recursive: true, force: true })
