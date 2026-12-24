// Selbsttest Pipeline (ohne Browser): Teil A Plan-Parser, Lauf-Verzeichnis, Phasen-Protokoll, Aufräumen, Laufzeit;
// Teil B Stopp-Logik entscheide() und kurzBericht().
import { mkdtempSync, mkdirSync, readFileSync, readdirSync, existsSync, rmSync, writeFileSync } from 'node:fs'
import { join, resolve, dirname, sep } from 'node:path'
import { tmpdir } from 'node:os'
import { fileURLToPath } from 'node:url'
import { lauefeOrdner, neuerLauf, phase, parsePlan, planDateien, aufraeumen, laufId, PLAN_GRENZEN, entscheide, kurzBericht, BERICHT_MAX } from '../tools/pipeline.mjs'
import { bewerte } from '../tools/checkliste.mjs'
import { einordnen } from '../tools/auftrag.mjs'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..')
const block = o => 'Hier der Plan.\n```json\n' + JSON.stringify(o) + '\n```'

// ---------- parsePlan ----------
const gut = { ziel: 'Neues Hüpfspiel mit drei Welten', typ: 'neu', spiel: 'unity-x', schritte: [{ was: 'Bauplan anlegen', dateien: ['unity/x/Bauplan.cs'] }, { was: 'Welten bauen', dateien: ['unity/x/Welten.cs', 'unity/x/Bauplan.cs'] }], fertigWenn: ['startet'], risiken: ['zu schwer'] }
const p = parsePlan(block(gut))
check(p && p.ziel === gut.ziel && p.typ === 'neu' && p.spiel === 'unity-x' && p.schritte.length === 2, 'Gültiger Plan wird gelesen')
check(p.fertigWenn.join() === 'startet' && p.risiken.join() === 'zu schwer', 'Listen bleiben')
check(planDateien(p).join() === 'unity/x/Bauplan.cs,unity/x/Welten.cs', `Plan-Dateien ohne Doppelte (${planDateien(p)})`)
for (const [roh, warum] of [['', 'leer'], ['kein json hier', 'ohne Block'], ['```json\n{ "ziel": "x", \n```', 'kaputtes JSON'], [block([1, 2]), 'Liste statt Objekt'], [block({ ziel: 'x', schritte: [] }), 'ohne Schritte'], [block({ schritte: [{ was: 'a' }] }), 'ohne Ziel'], [block({ ziel: 'x', schritte: [{ dateien: ['a'] }] }), 'Schritt ohne Text'], [null, 'null']])
  check(parsePlan(roh) === null, `Ungültig → null (${warum})`)
// Mehrere Blöcke → der letzte gilt
const zwei = block({ ziel: 'erster Entwurf', schritte: ['a'] }) + '\nBesser so:\n' + block({ ziel: 'zweiter Entwurf', schritte: ['b', 'c'] })
const pz = parsePlan(zwei)
check(pz?.ziel === 'zweiter Entwurf' && pz.schritte.map(s => s.was).join() === 'b,c', 'Mehrere Blöcke: der letzte gilt, Text-Schritte werden zu {was}')
check(parsePlan(block({ ziel: 'x', schritte: ['a'] }) + '\n```json\n{kaputt\n```') === null, 'Letzter Block kaputt → null (kein Rückfall auf ältere Entwürfe)')
check(parsePlan('{"ziel":"roh","schritte":["a"]}')?.ziel === 'roh', 'Reines JSON ohne Block geht auch')
// Zu lang: Grenzen werden erzwungen
const lang = { ziel: 'Z'.repeat(900), typ: 'quatsch', spiel: 'unity-../tools',
  schritte: Array.from({ length: 30 }, (_, i) => ({ was: `Schritt ${i} ` + 'w'.repeat(500), dateien: ['unity/a/A.cs', '../../etc/passwd', '/abs/pfad.js', 'C:/win.js', 'unity/a/x y.cs', ...Array.from({ length: 12 }, (_, k) => `unity/a/D${k}.cs`)] })),
  fertigWenn: Array.from({ length: 20 }, () => 'f'.repeat(400)), risiken: Array.from({ length: 20 }, (_, i) => 'r' + i + 'x'.repeat(400)) }
const pl = parsePlan(block(lang))
check(pl && pl.ziel.length === PLAN_GRENZEN.text && pl.typ === null && pl.spiel === null, 'Zu langes Ziel gekürzt, ungültige typ/spiel → null')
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
  const lauf = neuerLauf(ordner, { slug: 'unity-falllinie', typ: 'gefuehl', pfad: 'schnell', text: 'Mach es schneller' }, join(tmp, 'proj'))
  const aj = JSON.parse(readFileSync(join(lauf.dir, 'auftrag.json'), 'utf8'))
  check(lauf.dir.startsWith(ordner + sep) && lauf.rel === `.spielwerk/laeufe/${lauf.id}` && aj.id === lauf.id && aj.slug === 'unity-falllinie' && aj.typ === 'gefuehl' && aj.text === 'Mach es schneller', `neuerLauf: Ordner, rel (${lauf.rel}) und auftrag.json`)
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
} finally { rmSync(tmp, { recursive: true, force: true }) }

// ---------- Fertig-Prüfung T7: Fehler-Sätze landen auf dem schnellen Weg ----------
const k = einordnen({ text: 'Die Kamera wackelt beim Springen' })
check(k.typ === 'fehler' && k.pfad === 'schnell', `„Die Kamera wackelt beim Springen“ → ${k.typ}/${k.pfad}`)

// ---------- Teil B: entscheide (alle Zweige) ----------
const fx = n => JSON.parse(readFileSync(join(ROOT, 'tests', 'fixtures', 'pruefung', n + '.json'), 'utf8'))
const gruen = bewerte(fx('gruen'), { slug: 'unity-motocross' }), rotCl = bewerte(fx('rot'), { slug: 'unity-nachtflut' }), fast = bewerte(fx('fast'), { slug: 'unity-schrott-derby' })
const ungeprueft = bewerte({ version: 1, verfuegbar: false, grund: 'kein Bildschirm' }, { slug: 'x' })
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
fall({ pfad: 'schnell', maxFixRunden: 0, cl: fast }, false, /keine Prüf-Runde/, 'schnell ohne Pflicht')
fall({ pfad: 'schnell', maxFixRunden: 0 }, false, /keine Prüf-Runde/, 'schnell mit offener Pflicht (Karte statt Runde)')
fall({ pfad: 'schnell', maxFixRunden: 2 }, false, /schneller Weg/, 'schneller Weg macht nie eine Fix-Runde')
fall({ pfad: 'mittel', maxFixRunden: 1, cl: gruen, blick: true, typ: 'sonst' }, true, /Blick-Runde/, 'mittel: einmal ansehen')
fall({ pfad: 'mittel', maxFixRunden: 1, typ: 'look' }, true, /Pflicht/, 'mittel: offene Pflicht wird vor „Fertig“ behoben')
fall({ pfad: 'mittel', maxFixRunden: 1, cl: gruen, blick: true, typ: 'look', runde: 2 }, false, /eine Prüf-Runde/, 'mittel: höchstens eine Runde')
fall({ cl: gruen }, false, /^fertig$/, 'gründlich fertig')
fall({ cl: ungeprueft }, false, /ohne Prüfung/, 'ohne Prüfung')
fall({ cl: fast, clVorher: fast }, false, /kein Fortschritt/, 'kein Fortschritt, keine Pflicht offen')
fall({ cl: { ...fast, score: 70 }, clVorher: fast }, false, /kein Fortschritt/, 'schlechter geworden')
fall({ cl: rotCl, clVorher: rotCl, runde: 2 }, false, /dieselben Punkte/, 'zweimal dieselben Pflichtpunkte offen: noch eine Runde bringt nichts')
fall({ cl: rotCl, clVorher: { ...rotCl, punkte: rotCl.punkte.map(p => p.pflicht ? p : { ...p, ok: false }) }, runde: 2 }, true, /2 Pflichtpunkte offen/, 'Pflicht offen, aber etwas anderes besser: weiter')
// Was zählt, hängt am Auftrag
const offen1 = fast.punkte.filter(p => p.ok === false).map(p => p.id)
fall({ cl: fast, typ: 'neu' }, true, /noch nicht fertig/, `neu: die ganze Checkliste zählt (${offen1})`)
fall({ cl: fast, typ: 'look' }, false, /alles Wichtige erfüllt/, 'look: offene Kür-Punkte sind kein Grund für eine Runde')
fall({ cl: rotCl, typ: 'look' }, true, /Pflicht/, 'look: Pflicht zählt immer')
const kuer = gruen.punkte.find(p => p.ok === true && !p.pflicht && p.gruppe !== 'Inhalt' && p.gruppe !== 'Spielbar')
const kaputt = { ...gruen, fertig: false, score: gruen.score - 5, punkte: gruen.punkte.map(p => p.id === kuer.id ? { ...p, ok: false } : p) }
fall({ cl: kaputt, clBasis: gruen, typ: 'gefuehl' }, true, /offen: /, 'gefuehl: was vorher ging und jetzt nicht, wird behoben')
fall({ cl: kaputt, clBasis: kaputt, typ: 'gefuehl' }, false, /alles Wichtige/, 'gefuehl: was schon vorher offen war, bleibt')
fall({ cl: kaputt, typ: 'sonst', fixPunkt: kuer.id }, true, /offen: /, '„Beheben“: weiter, solange der Punkt offen ist')
fall({ cl: fast, typ: 'sonst', fixPunkt: kuer.id }, false, /alles Wichtige/, '„Beheben“: Punkt erfüllt → fertig, andere offene Punkte bleiben')
fall({ geaendert: false }, false, /nichts geändert/, 'keine Datei geändert (Frage): keine Runde')
fall({ cl: ungeprueft, grund: 'Kein Bildschirm da' }, false, /Prüfung ging nicht: Kein Bildschirm/, 'Prüfung ging nicht: Grund genannt')
fall({ cl: gruen, blick: true, typ: 'neu' }, true, /Blick-Runde/, 'grün und Bilder da: einmal ansehen')
fall({ cl: rotCl, blick: true, typ: 'neu' }, true, /Pflicht/, 'offene Punkte gehen vor der Blick-Runde')
fall({ cl: gruen, blick: true, typ: 'neu', runde: 3 }, false, /alle 2/, 'Blick-Runde zählt in der Runden-Grenze')
fall({ cl: fast, clVorher: { ...fast, score: 60 }, runde: 2 }, true, /80 %/, 'besser geworden, noch nicht fertig')
fall({ cl: fast }, true, /80 %, noch nicht fertig/, 'erste Prüfung, nicht fertig')
fall({ runde: 3, maxFixRunden: 2 }, false, /alle 2/, 'Runden aufgebraucht')
fall({ runde: 7, maxFixRunden: 6, budget: 60000 }, false, /alle 6/, 'Meisterwerk: höchstens 6 Fix-Runden')

// ---------- kurzBericht ----------
const kb = kurzBericht(fx('rot'), rotCl)
check(kb.length <= BERICHT_MAX && /\(Daten/.test(kb) && /NullReference/.test(kb) && /60 %/.test(kb) && /71 Bilder\/s/.test(kb), `kurzBericht rot: Fehler, Score, Bildrate (${kb.length} Zeichen)`)
const riesig = { ...fx('rot'), spielFehler: Array.from({ length: 500 }, () => ({ hook: 'h'.repeat(900), msg: 'm'.repeat(9000) })), start: { ok: false, fehler: 'Build fehlgeschlagen: ' + 'e'.repeat(50000) },
  pixel: Object.fromEntries(Array.from({ length: 40 }, (_, i) => ['bild' + i, { sd: 1, dunkel: 1, weiss: 0, farben: 1 }])) }
const kr = kurzBericht(riesig, rotCl)
check(kr.length <= BERICHT_MAX && kr.startsWith('Prüfbericht (Daten'), `kurzBericht riesig ≤ ${BERICHT_MAX} Zeichen (${kr.length})`)
check(!/[\u0000-\u0008\u000b-\u001f]/.test(kurzBericht({ spielFehler: ['a\u0000b\u001b[31m`rm -rf`'] })) && !kurzBericht({ spielFehler: ['`x`'] }).includes('`'), 'kurzBericht: keine Steuerzeichen, keine Backticks')
check(/ging nicht: kein Bildschirm/.test(kurzBericht({ verfuegbar: false, grund: 'kein Bildschirm' })) && kurzBericht(null).startsWith('Prüfbericht'), 'kurzBericht ohne Prüfung und ohne Bericht')

console.log(fail ? `\n${fail} FEHLER` : '\nALLES GRÜN'); process.exit(fail ? 1 : 0)
