// Selbsttest Doku: docs/kit-api.md + Rezepte + Spiele passen zum Kit.
// - Material-Liste in kit-api.md = assets/library/library.json (+ Himmel-Ordner). `--fix` schreibt sie neu.
// - Jeder 'lib:<id>' in Doku, Rezepten und Spielen existiert.
// - Spiele und Rezept-Beispiele lassen sich bauen; jeder tune-key zeigt auf einen Wert im Spec; Hooks laufen an.
// - Jedes Spiel in games/ (außer _vorlage) ist im Hub eingetragen.
import { readFileSync, writeFileSync, readdirSync, existsSync, statSync } from 'node:fs'
import { join } from 'node:path'
import * as esbuild from 'esbuild'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const LIB = JSON.parse(readFileSync('assets/library/library.json', 'utf8'))
const SKIES = readdirSync('assets/library/himmel').filter(d => statSync(join('assets/library/himmel', d)).isDirectory()).sort()
const GROUPS = ['gelaende', 'stadt', 'aussen', 'innen']
const IDS = new Set([...LIB.map(e => e.id), ...SKIES])
// Art-Styles + Grafik-Profile aus dem Kit (Quelltext lesen, ohne three.js zu laden)
const STYLE_KEYS = [...readFileSync('src/kit/styles.js', 'utf8').matchAll(/^  (\w+): \{ name: '[^']+', base: /gm)].map(m => m[1])
const gfxSrc = readFileSync('src/hub/gfx.js', 'utf8')
const PROFILE_KEYS = [...gfxSrc.split('export const PROFILES')[1].matchAll(/^  (\w+): \{ name:/gm)].map(m => m[1])
const GFX_KEYS = [...gfxSrc.split('export const GFX_ROWS')[1].split('export const GFX_KEYS')[0].matchAll(/key: '(\w+)'|pct\('(\w+)'/g)].map(m => m[1] || m[2])
check(STYLE_KEYS.length >= 10 && PROFILE_KEYS.length >= 8 && GFX_KEYS.length >= 40, `Kit: ${STYLE_KEYS.length} Art-Styles, ${PROFILE_KEYS.length} Grafik-Profile, ${GFX_KEYS.length} Grafik-Zeilen gefunden`)
// Doku nennt jeden Art-Style und jedes Profil
{ const api = readFileSync('docs/kit-api.md', 'utf8'); const miss = [...STYLE_KEYS, ...PROFILE_KEYS].filter(k => !api.includes(`'${k}'`)); check(!miss.length, `kit-api.md nennt alle Art-Styles und Grafik-Profile${miss.length ? ' – fehlt: ' + miss.join(', ') : ''}`) }

// ---------- Material-Liste ----------
function libBlock() {
  const lines = ['<!-- lib:start (automatisch aus assets/library/library.json – node tests/docs.mjs --fix) -->']
  for (const g of GROUPS) {
    const es = LIB.filter(e => e.group === g)
    lines.push(`- **${g}** (${es.length}): ` + es.map(e => `\`${e.id}\` ${e.scale_m}`).join(' · '))
  }
  lines.push(`- **himmel** (${SKIES.length}, nur \`world.sky.hdri\`): ` + SKIES.map(s => `\`${s}\``).join(' · '))
  lines.push('<!-- lib:end -->')
  return lines.join('\n')
}
const API = 'docs/kit-api.md'
let api = readFileSync(API, 'utf8')
const RX = /<!-- lib:start[^]*?<!-- lib:end -->/
check(RX.test(api), 'kit-api.md hat den Bibliotheks-Block')
check(LIB.every(e => GROUPS.includes(e.group)), 'jede Bibliotheks-Gruppe ist bekannt')
if (process.argv.includes('--fix')) { api = api.replace(RX, libBlock()); writeFileSync(API, api); console.log('kit-api.md: Liste neu geschrieben') }
check(api.match(RX)?.[0] === libBlock(), 'Material-Liste in kit-api.md = library.json (sonst: node tests/docs.mjs --fix)')
check(api.split('\n').length <= 350, `kit-api.md bleibt kurz (${api.split('\n').length} Zeilen)`)

// ---------- lib:-Namen überall gültig ----------
const RECIPES = readdirSync('docs/rezepte').filter(f => f.endsWith('.md')).map(f => join('docs/rezepte', f))
const GAMES = readdirSync('games').filter(d => existsSync(join('games', d, 'game.js')))
const files = [API, 'CLAUDE.md', 'tools/hub-server.mjs', ...RECIPES, ...GAMES.map(d => join('games', d, 'game.js'))]
for (const f of files) {
  const bad = [...readFileSync(f, 'utf8').matchAll(/lib:([a-z0-9_]+)/g)].map(m => m[1]).filter(id => !IDS.has(id) && id !== 'start' && id !== 'end')
  check(!bad.length, `${f}: alle lib:-Namen gibt es${bad.length ? ' – fehlt: ' + [...new Set(bad)].join(', ') : ''}`)
}
for (const r of ['motocross', 'arena-derby', 'drift-platz', 'rennstrecke', 'ego-shooter', 'huepfspiel', 'neues-spiel']) check(api.includes(`${r}.md`) && existsSync(`docs/rezepte/${r}.md`), `Rezept ${r}.md da und verlinkt`)

// ---------- Spiele + Rezept-Beispiele bauen und prüfen ----------
// defineGame ohne three/Rapier: der Spec ist nur ein Objekt
const stub = { name: 'kit-stub', setup(b) { b.onResolve({ filter: /src\/kit\/runtime\.js$|^kit$/ }, () => ({ path: 'kit', namespace: 'stub' })); b.onLoad({ filter: /.*/, namespace: 'stub' }, () => ({ contents: 'export const defineGame = s => s', loader: 'js' })) } }
async function load(entry, contents) {
  const r = await esbuild.build({ bundle: true, write: false, format: 'esm', platform: 'node', plugins: [stub], logLevel: 'silent', ...(contents ? { stdin: { contents, resolveDir: '.', loader: 'js' } } : { entryPoints: [entry] }) })
  return (await import('data:text/javascript;base64,' + Buffer.from(r.outputFiles[0].text).toString('base64'))).default
}
const get = (o, k) => k.split('.').reduce((a, x) => a?.[x], o)
const v3 = (x, y, z) => ({ x, y, z })
function fakeG(spec) {
  const body = { linvel: () => v3(12, 0, 3), translation: () => v3(0, 0.5, 40) }
  const added = []
  const part = () => ({ isObject3D: true, userData: {} })
  return { score: 0, combo: 1, wave: 1, time: 0, rnd: Math.random, toast() { }, spawn() { }, damage() { }, enemies: () => [], text: spec.text || {},
    add(o) { if (!o?.isObject3D) throw new Error('g.add braucht ein 3D-Objekt'); added.push(o); return o }, remove() { }, scene: {},
    build: Object.fromEntries(['gate', 'ramp', 'crate', 'barrel', 'rock', 'tree', 'car'].map(k => [k, part])),
    THREE: new Proxy({}, { get: () => function () { return part() } }),
    fx: { spawn() { }, explosion() { }, flash() { }, shake() { }, slowmo() { }, hitstop() { } },
    player: { hp: 100, maxHp: 100, ammo: {}, body, car: { forward: () => v3(1, 0, 0), speed: () => 12, flip() { } } },
    bike: { x: 0, y: 0, z: 0, speed: 20, ground: true, crash: 0, yaw: 0 } }
}
function validate(name, spec) {
  const errs = []
  for (const k of ['title', 'pitch']) if (typeof spec[k] !== 'string' || !spec[k]) errs.push(k + ' fehlt')
  if (!STYLE_KEYS.includes(spec.style)) errs.push('style ungültig')
  if (spec.graphics != null && (typeof spec.graphics !== 'object' || (spec.graphics.preset != null && !PROFILE_KEYS.includes(spec.graphics.preset)))) errs.push(`graphics.preset ungültig (${PROFILE_KEYS.join(', ')})`)
  for (const k of Object.keys(spec.graphics || {})) if (k !== 'preset' && !GFX_KEYS.includes(k)) errs.push(`graphics.${k} unbekannt`)
  if (!Array.isArray(spec.camera) || !spec.camera.length) errs.push('camera fehlt')
  if (spec.runtime && !['moto', 'foot', 'huepf', 'trail'].includes(spec.runtime)) errs.push('runtime ungültig')
  if (spec.runtime === 'moto' && (!spec.bike || !spec.track?.segments)) errs.push('bike/track fehlt')
  for (const t of spec.tune || []) {
    const v = get(spec, t.key)
    if (v === undefined) errs.push(`tune ${t.key}: kein Wert im Spec`)
    else if (!t.type && typeof v !== 'number') errs.push(`tune ${t.key}: keine Zahl`)
    if (!t.group || !t.label) errs.push(`tune ${t.key}: group/label fehlt`)
  }
  try { const g = fakeG(spec); spec.on?.start?.(g); spec.on?.tick?.(g, 1 / 60); spec.on?.tick?.(g, 1 / 60) } catch (e) { errs.push('Hook-Fehler: ' + e.message) }
  check(!errs.length, `${name}: Spec gültig${errs.length ? ' – ' + errs.join('; ') : ''}`)
}
const main = readFileSync('src/hub/main.js', 'utf8')
for (const d of GAMES) {
  validate(`games/${d}`, await load(join('games', d, 'game.js')))
  if (existsSync(join('games', d, 'studio.json'))) {
    const { projectRegistry } = await import('../tools/studio.mjs')
    check(projectRegistry(process.cwd()).includes(`games/${d}/game.js`), `Studio: ${d} registriert`)
  } else if (d === 'schrott-derby') check(!main.match(/GAMES = \{[^}]*'schrott-derby':/), 'Derby nur für Altprojekte')
  else if (d !== '_vorlage') {
    check(main.includes(`games/${d}/game.js`), `games/${d} ist im Hub eingetragen`)
    check(new RegExp(`GAMES = \\{[^}]*'${d}':`).test(main), `games/${d}: Schlüssel in GAMES = Ordnername`)
  }
  else check(!main.includes('games/_vorlage/'), 'Vorlage ist nicht im Hub')
}
for (const f of RECIPES) {
  const block = readFileSync(f, 'utf8').match(/```js\n([^]*?)```/)?.[1]
  if (!block || !block.includes('defineGame(')) continue
  validate(f, await load(null, "import { defineGame } from 'kit'\n" + block.replaceAll("'../../src/kit/", "'./src/kit/"))) // Rezept-Pfade wie in games/<slug>/
}

console.log(fail ? `${fail} FEHLER` : 'DOKU GRÜN'); process.exit(fail ? 1 : 0)
