// Probespiel: ein Bot spielt ein Spiel im fertigen Hub (dist/hub) durch – headless, ohne Bild, so schnell es geht.
//
//   npm run build
//   node tools/probespiel.mjs [slug] [--mission id] [--stufe leicht|normal|schwer] [--gott]
//
// slug: Ordnername unter games/ (Standard haeuserkampf). Hat das Spiel eine Kampagne, laufen ohne --mission alle
// Missionen nacheinander; der Spielstand bleibt dabei unberührt. --gott: der Bot ist unverwundbar – der Lauf soll
// Fehler finden und nicht an der Schwierigkeit scheitern. Ende mit Code 1 bei Fehlern im Spiel oder auf der Seite,
// mit --gott auch, wenn eine Mission nicht geschafft wurde.
import { createServer } from 'node:http'
import { readFileSync, existsSync, statSync } from 'node:fs'
import { join, extname, resolve, sep } from 'node:path'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)

const STUFEN = ['leicht', 'normal', 'schwer']
const args = process.argv.slice(2), opt = { slug: null, mission: null, stufe: 'normal', gott: false }
for (let i = 0; i < args.length; i++) {
  const a = args[i]
  if (a === '--gott') opt.gott = true
  else if (a === '--mission' || a === '--stufe') {
    const v = args[++i]
    if (!v || v.startsWith('--')) ende(`Nach ${a} fehlt der Wert.`)
    opt[a.slice(2)] = v
  } else if (a.startsWith('--')) ende(`Unbekannte Option ${a}.`)
  else if (opt.slug) ende(`Nur ein Spiel je Lauf (zweites: ${a}).`)
  else opt.slug = a
}
opt.slug ||= 'haeuserkampf'
if (!STUFEN.includes(opt.stufe)) ende(`--stufe kennt nur ${STUFEN.join(', ')}.`)

function ende(text) {
  console.error(text + '\nAufruf: node tools/probespiel.mjs [slug] [--mission id] [--stufe leicht|normal|schwer] [--gott]')
  process.exit(2)
}

const ROOT = resolve('dist/hub')
if (!existsSync(join(ROOT, 'index.html'))) ende('dist/hub fehlt – erst „npm run build“.')
let chromium
try { ({ chromium } = require('playwright')) } catch { ende('Playwright ist nicht installiert (wie für die Tests in tests/e2e).') }

const TYPEN = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.jpg': 'image/jpeg', '.png': 'image/png', '.webp': 'image/webp', '.svg': 'image/svg+xml', '.json': 'application/json' }
const srv = createServer((q, s) => {
  const p = decodeURIComponent(q.url.split('?')[0].split('#')[0]).replace(/^\/$/, '/index.html'), f = resolve(join(ROOT, p))
  if (!f.startsWith(ROOT + sep) || !existsSync(f) || !statSync(f).isFile()) { s.writeHead(404); return s.end() }
  s.writeHead(200, { 'content-type': TYPEN[extname(f)] || 'application/octet-stream' }); s.end(readFileSync(f))
})
await new Promise(r => srv.listen(0, '127.0.0.1', r))

const zahl = (n, d = 0) => Number(n).toLocaleString('de-DE', { minimumFractionDigits: d, maximumFractionDigits: d })
const mss = sek => { const s = Math.round(sek); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0') }
function tabelle(kopf, zeilen) {
  const breit = kopf.map((k, i) => Math.max(k.length, ...zeilen.map(z => String(z[i]).length)))
  const zeile = z => z.map((v, i) => String(v).padEnd(breit[i])).join('  ').trimEnd()
  console.log(zeile(kopf)); console.log(breit.map(b => '-'.repeat(b)).join('  '))
  for (const z of zeilen) console.log(zeile(z))
}

let code = 0
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
try {
  const page = await (await browser.newContext({ viewport: { width: 1280, height: 720 } })).newPage()
  const seite = [] // Fehler der Seite außerhalb des Spiels (Ausnahmen, console.error)
  page.on('pageerror', e => seite.push(String(e?.message || e)))
  page.on('console', m => { if (m.type() === 'error') seite.push(m.text()) })
  await page.addInitScript(slug => { try { localStorage.setItem('spielwerk-spiel', slug); sessionStorage.setItem('sw-play', slug); localStorage.setItem('spielwerk-gpu-hinweis', '"aus"') } catch { } }, opt.slug)
  await page.goto(`http://127.0.0.1:${srv.address().port}/index.html#webgl&q=low`)
  await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 180000 })
  const start = await page.evaluate(() => {
    const H = window.__hub
    if (H.error) return { fehler: H.error }
    H.manual = true
    const def = H.gameDef()
    return { slug: H.spec().slug, titel: def.title, laufzeit: def.runtime || 'car', missionen: def.kampagne ? def.kampagne.missionen.map(m => ({ id: m.id, name: m.name })) : null }
  })
  if (start.fehler) throw new Error('Der Hub startet nicht: ' + start.fehler)
  if (start.slug !== opt.slug) throw new Error(`Das Spiel „${opt.slug}“ gibt es im Hub nicht (geladen wurde ${start.slug}).`)
  if (opt.mission && !start.missionen?.some(m => m.id === opt.mission)) {
    throw new Error(start.missionen ? `Mission „${opt.mission}“ gibt es nicht. Vorhanden: ${start.missionen.map(m => m.id).join(', ')}` : `${start.titel} hat keine Kampagne – ohne --mission starten.`)
  }
  const laeufe = !start.missionen ? [{ id: null, name: start.titel }] : opt.mission ? start.missionen.filter(m => m.id === opt.mission) : start.missionen
  console.log(`Probespiel ${start.titel} (${opt.slug}) · Grafik Niedrig · ${start.missionen ? 'Stufe ' + opt.stufe : 'ohne Kampagne'}${opt.gott ? ' · Bot unverwundbar' : ''}`)

  const zeilen = [], hinweise = []
  for (const lauf of laeufe) {
    const vorher = seite.length
    const b = await page.evaluate(async ([mission, stufe, gott]) => {
      const H = window.__hub
      try {
        const r = await H.probespiel({ mission: mission ?? undefined, stufe, gott })
        H.stepFrames(1) // ein Bild vom Endstand: daran hängen Zeichenaufrufe und Dreiecke
        const d = H.drawInfo()
        return { ...r, calls: d.calls, tris: d.tris }
      } catch (e) { return { abbruch: String(e?.message || e) } }
    }, [lauf.id, opt.stufe, opt.gott])
    const neu = seite.slice(vorher), name = lauf.id ? `${lauf.id} ${lauf.name}` : lauf.name
    if (b.abbruch) { zeilen.push([name, 'kein Lauf', '-', '-', '-', '-', '-', '-', '-']); hinweise.push(`${name}: ${b.abbruch}`); code = 1; continue }
    const ms = b.schrittMs
    zeilen.push([name, b.grund, b.schritte, mss(b.simSek), `${zahl(ms.avg, 2)} / ${zahl(ms.p95, 2)} / ${zahl(ms.max, 1)}`, b.fehler.length + neu.length, b.versetzt, b.calls, zahl(b.tris)])
    for (const f of b.fehler) hinweise.push(`${name}: Fehler im Spiel (${f.hook}): ${f.msg}`)
    for (const f of neu) hinweise.push(`${name}: Fehler auf der Seite: ${f}`)
    if (!b.ok && b.stelle) hinweise.push(`${name}: ${b.grund} – ${b.stelle}`)
    if (b.fehler.length || neu.length || (opt.gott && !b.ok)) code = 1
  }
  console.log('')
  tabelle(['Lauf', 'Grund', 'Schritte', 'Spielzeit', 'Schritt ms (Mittel / p95 / max)', 'Fehler', 'versetzt', 'Zeichenaufrufe', 'Dreiecke'], zeilen)
  if (hinweise.length) { console.log(''); for (const h of hinweise) console.log(h) }
  console.log('\n' + (code ? 'PROBESPIEL ROT' : 'PROBESPIEL GRÜN'))
} catch (e) {
  console.error(String(e?.message || e)); code = 1
} finally {
  await browser.close(); srv.close()
}
process.exit(code)
