// Probespiel: ein Bot spielt ein Spiel im fertigen Hub (dist/hub) durch – headless, ohne Bild, so schnell es geht.
//
//   npm run build
//   node tools/probespiel.mjs [slug] [--mission id] [--stufe leicht|normal|schwer] [--gott]
//
// slug: Ordnername unter games/ (Standard haeuserkampf). Hat das Spiel eine Kampagne, laufen ohne --mission alle
// Missionen nacheinander; der Spielstand bleibt dabei unberührt. --gott: der Bot ist unverwundbar – der Lauf soll
// Fehler finden und nicht an der Schwierigkeit scheitern. Ende mit Code 1 bei Fehlern im Spiel oder auf der Seite,
// mit --gott auch, wenn eine Mission nicht geschafft wurde.
import { existsSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { serviereDist, starteBrowser, oeffneSpiel, probeLauf } from './probespiel-kern.mjs'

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
let browser
try { browser = await starteBrowser({ treiber: 'playwright' }) } catch (e) { if (/kein Prüf-Browser/.test(e?.message)) ende('Playwright ist nicht installiert (wie für die Tests in tests/e2e).'); throw e }
const srv = await serviereDist(ROOT)

const zahl = (n, d = 0) => Number(n).toLocaleString('de-DE', { minimumFractionDigits: d, maximumFractionDigits: d })
const mss = sek => { const s = Math.round(sek); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0') }
function tabelle(kopf, zeilen) {
  const breit = kopf.map((k, i) => Math.max(k.length, ...zeilen.map(z => String(z[i]).length)))
  const zeile = z => z.map((v, i) => String(v).padEnd(breit[i])).join('  ').trimEnd()
  console.log(zeile(kopf)); console.log(breit.map(b => '-'.repeat(b)).join('  '))
  for (const z of zeilen) console.log(zeile(z))
}

let code = 0
let seite = null
try {
  seite = await oeffneSpiel(browser, srv.url, opt.slug, { breite: 1280, hoehe: 720, timeoutMs: 180000 })
  const start = await seite.auswerten(() => {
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
    const vorher = seite.fehler.length
    const b = await probeLauf(seite, { mission: lauf.id, stufe: opt.stufe, gott: opt.gott })
    const neu = seite.fehler.slice(vorher), name = lauf.id ? `${lauf.id} ${lauf.name}` : lauf.name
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
  await seite?.schliessen(); await browser.schliessen(); await srv.close()
}
process.exit(code)
