import {publishPacks} from './game-packs.mjs'
// Baut den Hub nach dist/hub: index.html, hub.css, gehashte JS-Chunks (Engine getrennt vom Spiel).
import { projectRegistry } from './studio.mjs'
import * as esbuild from 'esbuild'
import { rmSync, mkdirSync, readFileSync, writeFileSync, readdirSync, statSync, renameSync, existsSync, cpSync } from 'node:fs'
import { join, resolve } from 'node:path'

// In einen Nebenordner bauen und erst bei Erfolg tauschen: ein kaputter Bau lässt die alte Vorschau stehen.
const final = 'dist/hub', out = `dist/hub.next-${process.pid}`
rmSync(out, { recursive: true, force: true }); mkdirSync(out, { recursive: true })
const r = await esbuild.build({
  entryPoints: { hub: 'src/hub/main.js' }, bundle: true, splitting: true, format: 'esm', minify: true,
  target: 'es2022', outdir: out, entryNames: '[name].[hash]', chunkNames: 'engine.[hash]', metafile: true,
  legalComments: 'none', logLevel: 'warning',
  // three-Addons (GLTFLoader) importieren „three“: auf die WebGPU-Ausgabe umbiegen, sonst käme der alte WebGL-Renderer mit.
  plugins: [{ name: 'studio', setup(b) {
    b.onResolve({ filter: /^studio:projects$/ }, () => ({ path: 'projects', namespace: 'studio' }))
    b.onLoad({ filter: /.*/, namespace: 'studio' }, () => ({ contents: projectRegistry(process.cwd()), resolveDir: process.cwd() }))
  } }, { name: 'three-webgpu', setup(b) { b.onResolve({ filter: /^three$/ }, () => ({ path: resolve('node_modules/three/build/three.webgpu.js') })) } }],
}).catch(e => { rmSync(out, { recursive: true, force: true }); throw e })
await publishPacks(out,r.metafile.outputs)
const main = Object.keys(r.metafile.outputs).find(f => /hub\.[A-Z0-9]+\.js$/i.test(f)).split('/').pop()
writeFileSync(join(out, 'index.html'), readFileSync('src/hub/index.html', 'utf8').replace('__MAIN__', './' + main))
cpSync('src/hub/recover.js', join(out, 'recover.js'))
cpSync('src/hub/covers',join(out,'covers'),{recursive:true})
writeFileSync(join(out, 'hub.css'), readFileSync('src/hub/hub.css', 'utf8'))
// Heruntergeladene Modelle: games/<slug>/assets/** → dist/hub/games/<slug>/assets/** (ohne halbfertige .laden-Ordner)
let assetBytes = 0
for (const g of existsSync('games') ? readdirSync('games') : []) {
  const src = join('games', g, 'assets')
  if (!/^[a-z0-9-]+$/.test(g) || !existsSync(src) || !statSync(src).isDirectory()) continue
  cpSync(src, join(out, 'games', g, 'assets'), { recursive: true, filter: f => !/(^|[\\/])\./.test(f.slice(src.length)) })
  const walk = d => { for (const f of readdirSync(d)) { const p = join(d, f), s = statSync(p); if (s.isDirectory()) walk(p); else assetBytes += s.size } }
  walk(join(out, 'games', g, 'assets'))
}
// Textur-Bibliothek (CC0): assets/library/** → dist/hub/assets/library/** (Bilder kommen nicht ins JS)
if (existsSync('assets/library')) {
  cpSync('assets/library', join(out, 'assets', 'library'), { recursive: true, filter: f => !/(^|[\\/])\./.test(f.slice('assets/library'.length)) && !/contact\.jpg$/.test(f) })
  let b = 0; const walk = d => { for (const f of readdirSync(d)) { const p = join(d, f), s = statSync(p); if (s.isDirectory()) walk(p); else b += s.size } }
  walk(join(out, 'assets', 'library')); console.log('bibliothek'.padEnd(28), (b / 1024).toFixed(0).padStart(6), 'KB')
}
if (assetBytes) console.log('modelle'.padEnd(28), (assetBytes / 1024).toFixed(0).padStart(6), 'KB')
let total = 0
for (const f of readdirSync(out)) { if (f === 'games' || f === 'assets') continue; const s = statSync(join(out, f)).size; total += s; console.log(f.padEnd(28), (s / 1024).toFixed(0).padStart(6), 'KB') }
console.log('gesamt', (total / 1048576).toFixed(2), 'MB')
const old = `dist/hub.old-${process.pid}`
if (existsSync(final)) renameSync(final, old)
renameSync(out, final)
rmSync(old, { recursive: true, force: true })
