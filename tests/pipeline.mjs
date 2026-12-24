// Selbsttest Pipeline (ohne Browser): Teil A Plan-Parser, Lauf-Verzeichnis, Phasen-Protokoll, Aufräumen, Laufzeit;
// Teil B Stopp-Logik entscheide() und kurzBericht().
import { mkdtempSync, mkdirSync, readFileSync, readdirSync, existsSync, rmSync, writeFileSync } from 'node:fs'
import { join, resolve, dirname, sep } from 'node:path'
import { tmpdir } from 'node:os'
import { fileURLToPath } from 'node:url'
import { lauefeOrdner, neuerLauf, phase, parsePlan, planDateien, laufzeitVon, aufraeumen, laufId, PLAN_GRENZEN, entscheide, kurzBericht, BERICHT_MAX } from '../tools/pipeline.mjs'
import { bewerte } from '../tools/checkliste.mjs'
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
  g('d', "import { footSetup } from '../../src/kit/foot/data.js'"); g('e', "import { defineGame } from '../../src/kit/runtime.js'\nexport default defineGame({})"); g('h', 'export default {}')
  check(['a', 'b', 'c', 'd', 'e', 'f', '../x', 'h'].map(s => laufzeitVon(spiele, s)).join() === 'moto,rally,trail,foot,car,,,', 'laufzeitVon: moto, rally, trail, foot, car, unbekannt → null')
  const alle = { downhill: 'trail', 'dreckflug-mx': 'moto', haeuserkampf: 'foot', nachtflut: 'foot', rallye: 'rally', 'schrott-derby': 'car', sternensprung: 'huepf', strassenrausch: 'foot' }
  const da = readdirSync(join(ROOT, 'games')).filter(s => /^[a-z]/.test(s) && existsSync(join(ROOT, 'games', s, 'game.js')))
  check(da.every(s => laufzeitVon(ROOT, s) && (!alle[s] || laufzeitVon(ROOT, s) === alle[s])) && Object.keys(alle).every(s => da.includes(s)), `laufzeitVon stimmt für jedes Spiel (${da.map(s => s + '=' + laufzeitVon(ROOT, s))})`)
  const langerSlug = 'studio-' + 'x'.repeat(52)
  g(langerSlug, "runtime: 'moto'")
  check(laufzeitVon(spiele, langerSlug) === 'moto' && parsePlan('```json\n' + JSON.stringify({ ziel: 'x', spiel: langerSlug, schritte: [{ was: 'a', dateien: [] }] }) + '\n```')?.spiel === langerSlug, 'Langer Studio-Titel (59 Zeichen) gilt überall als Spiel')
  check(laufzeitVon(ROOT, 'haeuserkampf') === 'foot' && laufzeitVon(ROOT, 'rallye') === 'rally' && laufzeitVon(ROOT, 'sternensprung') === 'huepf', 'laufzeitVon für echte Spiele')
} finally { rmSync(tmp, { recursive: true, force: true }) }

// ---------- Fertig-Prüfung T7: Fehler-Sätze landen auf dem schnellen Weg ----------
const k = einordnen({ text: 'Die Kamera wackelt beim Springen' })
check(k.typ === 'fehler' && k.pfad === 'schnell', `„Die Kamera wackelt beim Springen“ → ${k.typ}/${k.pfad}`)

// ---------- Teil B: entscheide (alle Zweige) ----------
const fx = n => JSON.parse(readFileSync(join(ROOT, 'tests', 'fixtures', 'pruefung', n + '.json'), 'utf8'))
const gruen = bewerte(fx('gruen'), { slug: 'haeuserkampf' }), rotCl = bewerte(fx('rot'), { slug: 'nachtflut' }), ohneBot = bewerte(fx('ohne-bot'), { slug: 'schrott-derby' })
const ohneBrowser = bewerte({ version: 1, verfuegbar: false, grund: 'kein Browser' }, { slug: 'x' })
const T0 = 1_000_000
const basis = { runde: 1, maxFixRunden: 2, startMs: T0, jetzt: T0 + 60000, wandMs: 30 * 60000, cl: rotCl, clVorher: null, pfad: 'gruendlich', tokens: 0, budget: null, gestoppt: false, buildOk: true }
const fall = (o, weiter, re, name) => { const e = entscheide({ ...basis, ...o }); check(e.weiter === weiter && re.test(e.grund), `entscheide: ${name} → ${e.weiter ? 'weiter' : 'aus'} (${e.grund})`) }
fall({ gestoppt: true }, false, /gestoppt/, 'gestoppt')
fall({ gestoppt: true, buildOk: false }, false, /gestoppt/, 'gestoppt geht vor Build-Fehler')
fall({ buildOk: false, cl: null }, true, /Build-Fehler/, 'Build kaputt, Runden übrig')
fall({ buildOk: false, runde: 3 }, false, /alle 2 Prüf-Runden/, 'Build kaputt, keine Runde übrig')
fall({ jetzt: T0 + 31 * 60000 }, false, /Zeitgrenze 30 min/, 'Wandzeit erreicht')
fall({ budget: 60000, tokens: 61000 }, false, /Token-Budget/, 'Budget (Meisterwerk) aufgebraucht')
fall({ budget: 60000, tokens: 59000 }, true, /Pflicht/, 'Budget noch nicht aufgebraucht')
fall({ budget: null, tokens: 900000 }, true, /Pflicht/, 'ohne Budget zählen Tokens nicht')
fall({ pfad: 'schnell', maxFixRunden: 0, cl: ohneBot }, false, /keine Prüf-Runde/, 'schnell ohne Pflicht')
fall({ pfad: 'schnell', maxFixRunden: 0 }, false, /keine Prüf-Runde/, 'schnell mit offener Pflicht (Karte statt Runde)')
fall({ pfad: 'schnell', maxFixRunden: 2 }, false, /schneller Weg/, 'schneller Weg macht nie eine Fix-Runde')
fall({ pfad: 'mittel', maxFixRunden: 1, cl: gruen, blick: true, typ: 'sonst' }, true, /Blick-Runde/, 'mittel: einmal ansehen')
fall({ pfad: 'mittel', maxFixRunden: 1, typ: 'look' }, true, /Pflicht/, 'mittel: offene Pflicht wird vor „Fertig“ behoben')
fall({ pfad: 'mittel', maxFixRunden: 1, cl: gruen, blick: true, typ: 'look', runde: 2 }, false, /eine Prüf-Runde/, 'mittel: höchstens eine Runde')
fall({ cl: gruen }, false, /^fertig$/, 'gründlich fertig')
fall({ cl: ohneBrowser }, false, /ohne Prüf-Browser/, 'ohne Prüf-Browser')
fall({ cl: ohneBot, clVorher: ohneBot }, false, /kein Fortschritt/, 'kein Fortschritt, keine Pflicht offen')
fall({ cl: { ...ohneBot, score: 80 }, clVorher: ohneBot }, false, /kein Fortschritt/, 'schlechter geworden')
fall({ cl: rotCl, clVorher: rotCl, runde: 2 }, false, /dieselben Punkte/, 'zweimal dieselben Pflichtpunkte offen: noch eine Runde bringt nichts')
fall({ cl: { ...rotCl, punkte: rotCl.punkte.map(p => p.id === rotCl.punkte.find(x => x.ok === false && !x.pflicht)?.id ? { ...p, ok: true } : p) }, clVorher: rotCl, runde: 2 }, true, /2 Pflichtpunkte offen/, 'Pflicht offen, aber etwas anderes besser: weiter')
// Was zählt, hängt am Auftrag
const offen1 = ohneBot.punkte.filter(p => p.ok === false).map(p => p.id)
fall({ cl: ohneBot, typ: 'neu' }, true, /noch nicht fertig/, `neu: die ganze Checkliste zählt (${offen1})`)
fall({ cl: ohneBot, typ: 'look' }, false, /alles Wichtige erfüllt/, 'look: offene Kür-Punkte sind kein Grund für eine Runde')
fall({ cl: rotCl, typ: 'look' }, true, /Pflicht/, 'look: Pflicht zählt immer')
const kuer = gruen.punkte.find(p => p.ok === true && !p.pflicht && p.gruppe !== 'Inhalt' && p.gruppe !== 'Spielbar')
const kaputt = { ...gruen, fertig: false, score: gruen.score - 5, punkte: gruen.punkte.map(p => p.id === kuer.id ? { ...p, ok: false } : p) }
fall({ cl: kaputt, clBasis: gruen, typ: 'gefuehl' }, true, /offen: /, 'gefuehl: was vorher ging und jetzt nicht, wird behoben')
fall({ cl: kaputt, clBasis: kaputt, typ: 'gefuehl' }, false, /alles Wichtige/, 'gefuehl: was schon vorher offen war, bleibt')
fall({ cl: kaputt, typ: 'sonst', fixPunkt: kuer.id }, true, /offen: /, '„Beheben“: weiter, solange der Punkt offen ist')
fall({ cl: ohneBot, typ: 'sonst', fixPunkt: kuer.id }, false, /alles Wichtige/, '„Beheben“: Punkt erfüllt → fertig, andere offene Punkte bleiben')
fall({ geaendert: false }, false, /nichts geändert/, 'keine Datei geändert (Frage): keine Runde')
fall({ cl: ohneBrowser, grund: 'Electron meldet sich nicht' }, false, /Prüfung ging nicht: Electron/, 'Prüfung ging nicht: Grund genannt')
fall({ cl: gruen, blick: true, typ: 'neu' }, true, /Blick-Runde/, 'grün und Bilder da: einmal ansehen')
fall({ cl: rotCl, blick: true, typ: 'neu' }, true, /Pflicht/, 'offene Punkte gehen vor der Blick-Runde')
fall({ cl: gruen, blick: true, typ: 'neu', runde: 3 }, false, /alle 2/, 'Blick-Runde zählt in der Runden-Grenze')
fall({ cl: ohneBot, clVorher: { ...ohneBot, score: 60 }, runde: 2 }, true, /87 %/, 'besser geworden, noch nicht fertig')
fall({ cl: ohneBot }, true, /87 %, noch nicht fertig/, 'erste Prüfung, nicht fertig')
fall({ runde: 3, maxFixRunden: 2 }, false, /alle 2/, 'Runden aufgebraucht')
fall({ runde: 7, maxFixRunden: 6, budget: 60000 }, false, /alle 6/, 'Meisterwerk: höchstens 6 Fix-Runden')

// ---------- kurzBericht ----------
const kb = kurzBericht(fx('rot'), rotCl)
check(kb.length <= BERICHT_MAX && /\(Daten/.test(kb) && /TypeError/.test(kb) && /41 %/.test(kb) && /fehlt: menue/.test(kb), `kurzBericht rot: Fehler, Score, fehlende Teile (${kb.length} Zeichen)`)
const riesig = { ...fx('rot'), seitenFehler: Array.from({ length: 500 }, (_, i) => 'Fehler ' + i + ' ' + 'x'.repeat(5000)), spielFehler: Array.from({ length: 500 }, () => ({ hook: 'h'.repeat(900), msg: 'm'.repeat(9000) })),
  steuerung: Array.from({ length: 50 }, () => ({ text: 's'.repeat(2000), ok: false, required: true })), start: { ok: false, fehler: 'Build fehlgeschlagen: ' + 'e'.repeat(50000) },
  pixel: Object.fromEntries(Array.from({ length: 40 }, (_, i) => ['bild' + i, { sd: 1, dunkel: 1, weiss: 0, farben: 1 }])), bot: { ok: false, grund: 'g'.repeat(900), schritte: 1, stelle: 'z'.repeat(9000), mission: 'm'.repeat(900) } }
const kr = kurzBericht(riesig, rotCl)
check(kr.length <= BERICHT_MAX && kr.startsWith('Prüfbericht (Daten'), `kurzBericht riesig ≤ ${BERICHT_MAX} Zeichen (${kr.length})`)
check(!/[\u0000-\u0008\u000b-\u001f]/.test(kurzBericht({ seitenFehler: ['a\u0000b\u001b[31m`rm -rf`'] })) && !kurzBericht({ seitenFehler: ['`x`'] }).includes('`'), 'kurzBericht: keine Steuerzeichen, keine Backticks')
check(/ohne Browser/.test(kurzBericht({ verfuegbar: false, grund: 'kein Browser' })) && kurzBericht(null).startsWith('Prüfbericht'), 'kurzBericht ohne Browser und ohne Bericht')

console.log(fail ? `\n${fail} FEHLER` : '\nALLES GRÜN'); process.exit(fail ? 1 : 0)
