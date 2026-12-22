// Selbsttest Pipeline Teil A (ohne Browser): Plan-Parser, Lauf-Verzeichnis, Phasen-Protokoll, Aufräumen, Laufzeit.
import { mkdtempSync, mkdirSync, readFileSync, readdirSync, existsSync, rmSync, writeFileSync } from 'node:fs'
import { join, resolve, dirname, sep } from 'node:path'
import { tmpdir } from 'node:os'
import { fileURLToPath } from 'node:url'
import { lauefeOrdner, neuerLauf, phase, parsePlan, planDateien, laufzeitVon, aufraeumen, laufId, PLAN_GRENZEN } from '../tools/pipeline.mjs'
import { einordnen } from '../tools/auftrag.mjs'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..')
const block = o => 'Hier der Plan.\n```json\n' + JSON.stringify(o) + '\n```'

// ---------- parsePlan ----------
const gut = { ziel: 'Neues Hüpfspiel mit drei Welten', typ: 'neu', spiel: 'studio-x', laufzeit: 'huepf', schritte: [{ was: 'game.js anlegen', dateien: ['games/studio-x/game.js'] }, { was: 'Welten bauen', dateien: ['games/studio-x/welten.js', 'games/studio-x/game.js'] }], kitBausteine: ['shell', 'musik', 'zauberei'], fertigWenn: ['startet'], risiken: ['zu schwer'] }
const p = parsePlan(block(gut))
check(p && p.ziel === gut.ziel && p.typ === 'neu' && p.spiel === 'studio-x' && p.laufzeit === 'huepf' && p.schritte.length === 2, 'Gültiger Plan wird gelesen')
check(p.kitBausteine.join() === 'shell,musik' && p.fertigWenn.join() === 'startet' && p.risiken.join() === 'zu schwer', 'Unbekannte Kit-Bausteine fallen weg, Listen bleiben')
check(planDateien(p).join() === 'games/studio-x/game.js,games/studio-x/welten.js', `Plan-Dateien ohne Doppelte (${planDateien(p)})`)
for (const [roh, warum] of [['', 'leer'], ['kein json hier', 'ohne Block'], ['```json\n{ "ziel": "x", \n```', 'kaputtes JSON'], [block([1, 2]), 'Liste statt Objekt'], [block({ ziel: 'x', schritte: [] }), 'ohne Schritte'], [block({ schritte: [{ was: 'a' }] }), 'ohne Ziel'], [block({ ziel: 'x', schritte: [{ dateien: ['a'] }] }), 'Schritt ohne Text'], [null, 'null']])
  check(parsePlan(roh) === null, `Ungültig → null (${warum})`)
// Mehrere Blöcke → der letzte gilt
const zwei = block({ ziel: 'erster Entwurf', schritte: ['a'] }) + '\nBesser so:\n' + block({ ziel: 'zweiter Entwurf', schritte: ['b', 'c'] })
const pz = parsePlan(zwei)
check(pz?.ziel === 'zweiter Entwurf' && pz.schritte.map(s => s.was).join() === 'b,c', 'Mehrere Blöcke: der letzte gilt, Text-Schritte werden zu {was}')
check(parsePlan(block({ ziel: 'x', schritte: ['a'] }) + '\n```json\n{kaputt\n```') === null, 'Letzter Block kaputt → null (kein Rückfall auf ältere Entwürfe)')
check(parsePlan('{"ziel":"roh","schritte":["a"]}')?.ziel === 'roh', 'Reines JSON ohne Block geht auch')
// Zu lang: Grenzen werden erzwungen
const lang = { ziel: 'Z'.repeat(900), typ: 'quatsch', spiel: '../tools', laufzeit: 'rakete',
  schritte: Array.from({ length: 30 }, (_, i) => ({ was: `Schritt ${i} ` + 'w'.repeat(500), dateien: ['games/a/game.js', '../../etc/passwd', '/abs/pfad.js', 'C:/win.js', 'games/a/x y.js', ...Array.from({ length: 12 }, (_, k) => `games/a/d${k}.js`)] })),
  fertigWenn: Array.from({ length: 20 }, () => 'f'.repeat(400)), risiken: Array.from({ length: 20 }, (_, i) => 'r' + i + 'x'.repeat(400)) }
const pl = parsePlan(block(lang))
check(pl && pl.ziel.length === PLAN_GRENZEN.text && pl.typ === null && pl.spiel === null && pl.laufzeit === null, 'Zu langes Ziel gekürzt, ungültige typ/spiel/laufzeit → null')
check(pl.schritte.length <= PLAN_GRENZEN.schritte && pl.schritte.every(s => s.was.length <= PLAN_GRENZEN.text && s.dateien.length <= PLAN_GRENZEN.dateien), `Höchstens 12 Schritte, Texte ≤ 300, ≤ 8 Dateien je Schritt (${pl.schritte.length})`)
check(pl.schritte.every(s => s.dateien.every(d => !d.includes('..') && !d.startsWith('/') && !/^[a-z]:/i.test(d) && !d.includes(' '))), 'Pfade mit .., absolut, Laufwerk oder Leerzeichen fallen weg')
check(JSON.stringify(pl).length <= PLAN_GRENZEN.gesamt && pl.risiken.length === 0, `Gesamt ≤ 4000 Zeichen (${JSON.stringify(pl).length}), zuerst Risiken gekürzt`)
check(parsePlan(block({ ziel: 'x\u0000\u0007 y\n\nz', schritte: ['a\tb'] }))?.ziel === 'x y z', 'Steuerzeichen und Zeilenumbrüche raus')

// ---------- Lauf-Verzeichnis ----------
check(lauefeOrdner(ROOT, {}) === join(ROOT, '.spielwerk', 'laeufe'), 'Standard: .spielwerk/laeufe im Projekt')
check(lauefeOrdner(ROOT, { SPIELWERK_LAEUFE: 'dist/test-laeufe' }) === join(ROOT, 'dist', 'test-laeufe'), 'SPIELWERK_LAEUFE relativ zum Projekt')
for (const v of ['/tmp/aussen', '..', '../nachbar', ROOT, ROOT + '-zwilling/x', ''])
  check(lauefeOrdner(ROOT, { SPIELWERK_LAEUFE: v }) === join(ROOT, '.spielwerk', 'laeufe'), `Außerhalb des Projekts → Standard (${v.replace(ROOT, 'ROOT') || 'leer'})`)
check(/^r-\d{8}-\d{6}-[0-9a-f]{4}$/.test(laufId()), `Lauf-ID ${laufId()}`)

const tmp = mkdtempSync(join(tmpdir(), 'pipeline-'))
try {
  const ordner = join(tmp, 'proj', '.spielwerk', 'laeufe')
  const lauf = neuerLauf(ordner, { slug: 'downhill', typ: 'gefuehl', pfad: 'schnell', text: 'Mach es schneller' }, join(tmp, 'proj'))
  const aj = JSON.parse(readFileSync(join(lauf.dir, 'auftrag.json'), 'utf8'))
  check(lauf.dir.startsWith(ordner + sep) && lauf.rel === `.spielwerk/laeufe/${lauf.id}` && aj.id === lauf.id && aj.slug === 'downhill' && aj.typ === 'gefuehl' && aj.text === 'Mach es schneller', `neuerLauf: Ordner, rel (${lauf.rel}) und auftrag.json`)
  // Phasen: SSE-Meldungen + zeiten.json
  const ev = []
  const ph = phase(lauf, 'plan', e => ev.push(e))
  await new Promise(r => setTimeout(r, 120))
  const e1 = ph.ende(true, '3 Schritte')
  check(ph.ende(false) === null, 'ende() zählt nur einmal')
  phase(lauf, 'bauen', e => ev.push(e)).ende(false)
  const zeiten = JSON.parse(readFileSync(join(lauf.dir, 'zeiten.json'), 'utf8'))
  check(zeiten.length === 2 && zeiten[0].name === 'plan' && zeiten[0].ok === true && zeiten[0].info === '3 Schritte' && zeiten[0].secs >= 0.1 && zeiten[1].ok === false && typeof zeiten[0].start === 'string', `zeiten.json: Name, Dauer, ok, Info (${JSON.stringify(zeiten[0])})`)
  check(ev.length === 4 && ev[0].type === 'phase' && ev[0].state === 'start' && ev[0].lauf === lauf.id && ev[1].state === 'ende' && ev[1].ok === true && ev[1].secs === e1.secs && ev[1].text === '3 Schritte', 'SSE: start + ende mit Lauf, Dauer, Text')
  check(lauf.phasen.map(x => `${x.name}:${x.ok}`).join() === 'plan:true,bauen:false', 'Lauf merkt sich die Phasen')
  const ohne = phase(null, 'auftrag', () => { throw new Error('kaputt') }).ende(true)
  check(ohne.name === 'auftrag', 'Phase ohne Lauf und mit kaputtem notify wirft nicht')
  // Aufräumen: behält die letzten 20, fremde Ordner bleiben
  const auf = join(tmp, 'auf')
  mkdirSync(auf)
  const namen = Array.from({ length: 25 }, (_, i) => `r-20261222-1200${String(i).padStart(2, '0')}-abcd`)
  for (const n of namen) mkdirSync(join(auf, n))
  mkdirSync(join(auf, 'eigenes')); writeFileSync(join(auf, 'r-20260101-000000-ffff'), 'datei, kein Ordner')
  const weg = aufraeumen(auf, 20)
  const rest = readdirSync(auf).filter(n => n.startsWith('r-2026122')).sort()
  check(weg === 5 && rest.length === 20 && rest[0] === namen[5] && rest.at(-1) === namen[24], `aufraeumen: 5 älteste weg, 20 neueste bleiben (${weg})`)
  check(existsSync(join(auf, 'eigenes')) && existsSync(join(auf, 'r-20260101-000000-ffff')), 'Fremde Ordner und Dateien bleiben')
  check(aufraeumen(join(tmp, 'gibtsnicht')) === 0, 'Fehlender Ordner: nichts zu tun')
  // Laufzeit aus game.js
  const spiele = join(tmp, 'proj')
  const g = (slug, src) => { mkdirSync(join(spiele, 'games', slug), { recursive: true }); writeFileSync(join(spiele, 'games', slug, 'game.js'), src) }
  g('a', "export default defineGame({ runtime: 'moto' })"); g('b', "runtime: 'trail', route: { bike: false }"); g('c', "runtime: 'trail', route: { bike: true }")
  g('d', "import { footSetup } from '../../src/kit/foot/data.js'"); g('e', 'export default defineGame({})')
  check(['a', 'b', 'c', 'd', 'e', 'f', '../x'].map(s => laufzeitVon(spiele, s)).join() === 'moto,rally,trail,foot,car,,', 'laufzeitVon: moto, rally, trail, foot, car, unbekannt → null')
  check(laufzeitVon(ROOT, 'haeuserkampf') === 'foot' && laufzeitVon(ROOT, 'rallye') === 'rally' && laufzeitVon(ROOT, 'sternensprung') === 'huepf', 'laufzeitVon für echte Spiele')
} finally { rmSync(tmp, { recursive: true, force: true }) }

// ---------- Fertig-Prüfung T7: Fehler-Sätze landen auf dem schnellen Weg ----------
const k = einordnen({ text: 'Die Kamera wackelt beim Springen' })
check(k.typ === 'fehler' && k.pfad === 'schnell', `„Die Kamera wackelt beim Springen“ → ${k.typ}/${k.pfad}`)

console.log(fail ? `\n${fail} FEHLER` : '\nALLES GRÜN'); process.exit(fail ? 1 : 0)
