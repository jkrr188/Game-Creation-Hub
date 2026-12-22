// Selbsttest der Spielprüfung im Dienst (tools/spielpruefung.mjs): prüft das gebaute dist/hub (vorher „npm run build“;
// tools/check.mjs baut vor Browser-Tests selbst). Kurzprüfung Dreckflug MX und Pass 17 gleichzeitig gestartet (laufen
// nacheinander), volle Prüfung Häuserkampf (Bot spielt Mission 1, gewinnt nach ~4300 Schritten), während ein zweiter Prozess das Lock noch 3 s hält.
import { existsSync, statSync, mkdtempSync, rmSync } from 'node:fs'
import { join } from 'node:path'
import { tmpdir } from 'node:os'
import { spawn } from 'node:child_process'
import { pruefeSpiel, verfuegbar, nacheinander, LOCK } from '../tools/spielpruefung.mjs'

const t0 = Date.now()
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const DIST = 'dist/hub'
if (!existsSync(join(DIST, 'index.html'))) { console.log('dist/hub fehlt – erst „npm run build“.'); process.exit(1) }
const v = verfuegbar()
if (!v.ok) { console.log(`SKIP: ${v.grund}`); process.exit(0) }
const OUT = mkdtempSync(join(tmpdir(), 'spielpruefung-test-'))
const groesse = (dir, datei) => { try { return statSync(join(dir, datei)).size } catch { return 0 } }

// ---------- Ohne Treiber: kein Throw, klarer Grund ----------
{
  const env = { SPIELWERK_PRUEF_TREIBER: 'electron' }
  const w = verfuegbar(env), b = await pruefeSpiel({ dist: DIST, slug: 'dreckflug-mx', out: join(OUT, 'x'), env })
  check(!w.ok && w.treiber === 'electron' && !!w.grund, `ohne nutzbaren Treiber: verfuegbar ok=false („${w.grund}“)`)
  check(b.version === 1 && b.verfuegbar === false && !!b.grund && !existsSync(join(OUT, 'x', 'bericht.json')), 'ohne Treiber: Bericht {verfuegbar:false, grund}, keine Dateien')
}

// ---------- In-Prozess: nacheinander ----------
{
  const spur = []
  const job = (n, ms) => nacheinander(async () => { spur.push('+' + n); await new Promise(r => setTimeout(r, ms)); spur.push('-' + n); return n })
  const r = await Promise.all([job(1, 150), job(2, 10), nacheinander(async () => { throw new Error('kaputt') }).catch(e => e.message), job(3, 10)])
  check(spur.join(' ') === '+1 -1 +2 -2 +3 -3' && r.join() === '1,2,kaputt,3', `nacheinander: eine zur Zeit, ein Fehler hält die Reihe nicht auf (${spur.join(' ')})`)
  check(!existsSync(LOCK), 'nacheinander: Lock danach frei')
}

// ---------- Kurz: Dreckflug MX und Pass 17 gleichzeitig gestartet ----------
const zeit = {}
const kurz = slug => { const a = Date.now(); return pruefeSpiel({ dist: DIST, slug, tiefe: 'kurz', out: join(OUT, slug) }).then(b => { zeit[slug] = { a, e: Date.now(), secs: b.secs }; return b }) }
const [mx, rallye] = await Promise.all([kurz('dreckflug-mx'), kurz('rallye')])
{
  const b = mx, dir = join(OUT, 'dreckflug-mx')
  console.log(`  dreckflug-mx kurz: ${b.secs} s (Laden ${b.start.ladeSek} s), Bilder ${b.bilder.map(x => x.datei).join(', ')}, Pixel Spiel ${JSON.stringify(b.pixel.spiel)}`)
  check(b.version === 1 && b.verfuegbar === true && b.slug === 'dreckflug-mx' && b.tiefe === 'kurz' && b.treiber === 'playwright', 'kurz: Kopf des Berichts')
  check(['start', 'seitenFehler', 'spielFehler', 'pixel', 'steuerung', 'zeichnen', 'fakten', 'bilder', 'secs'].every(k => k in b), 'kurz: alle Felder da')
  check(b.start.ok && !b.start.fehler && b.start.titel === 'MX & Trackbuilding' && b.start.laufzeit === 'moto', `kurz: Start ok (${b.start.titel}, ${b.start.laufzeit})`)
  check(!b.abgebrochen && !b.fehler, `kurz: ohne Abbruch (${b.abgebrochen || b.fehler || 'ok'})`)
  const gross = b.bilder.filter(x => groesse(dir, x.datei) > 5000)
  check(b.bilder.length >= 2 && gross.length === b.bilder.length, `kurz: ${b.bilder.length} Bilder, alle > 5 KB (${b.bilder.map(x => Math.round(groesse(dir, x.datei) / 1024) + ' KB').join(', ')})`)
  check(b.pixel.spiel?.sd > 8 && b.pixel.spiel.dunkel < 0.9 && b.pixel.spiel.farben > 12, `kurz: Spielbild nicht leer (sd ${b.pixel.spiel?.sd})`)
  check(Array.isArray(b.steuerung) && b.steuerung.length >= 3 && b.steuerung.every(s => 'text' in s && 'ok' in s && 'required' in s), `kurz: Steuerung (${b.steuerung.filter(s => s.ok).length}/${b.steuerung.length} ok)`)
  check(b.zeichnen?.calls > 0 && b.zeichnen.tris > 0, `kurz: Zeichenaufrufe ${b.zeichnen?.calls}, Dreiecke ${b.zeichnen?.tris}`)
  check(b.fakten?.pitchLen > 26 && b.fakten.keys >= 3 && b.fakten.tune.n > 0 && b.fakten.stile >= 3, `kurz: Fakten (${JSON.stringify(b.fakten)})`)
  check(Array.isArray(b.seitenFehler) && b.seitenFehler.length <= 10 && b.seitenFehler.every(f => f.length <= 300), `kurz: Seitenfehler gekürzt (${b.seitenFehler.length})`)
  check(b.secs < 150 && zeit['dreckflug-mx'].e - zeit['dreckflug-mx'].a > 0, `kurz: Dauer ${b.secs} s (unter 150 s)`)
  check(existsSync(join(dir, 'bericht.json')), 'kurz: bericht.json geschrieben')
}
{
  const f = rallye.fakten
  check(rallye.start.ok && rallye.start.laufzeit === 'rally', `Pass 17: Laufzeit ${rallye.start.laufzeit}`)
  check(f?.umfang?.art === 'strecken' && f.umfang.n === 3, `Pass 17: Umfang = 3 Wertungsprüfungen (${JSON.stringify(f?.umfang)})`)
  // Zwei gleichzeitige Aufrufe: der zweite beginnt erst, wenn der erste fertig ist
  const [x, y] = Object.values(zeit).sort((p, q) => p.e - q.e)
  check(y.e - y.secs * 1000 >= x.e - 1000, `gleichzeitig gestartet → nacheinander geprüft (zweite begann ${((y.e - y.secs * 1000 - x.e) / 1000).toFixed(1)} s nach dem Ende der ersten)`)
}

// ---------- Lock aus einem zweiten Prozess, Abbruch beim Warten, volle Prüfung Häuserkampf ----------
{
  const halter = spawn(process.execPath, ['-e', `
    const fs = require('fs'), p = require('path'), L = ${JSON.stringify(LOCK)}
    fs.mkdirSync(L); fs.writeFileSync(p.join(L, 'pid'), String(process.pid)); console.log('gesperrt')
    setTimeout(() => { fs.rmSync(L, { recursive: true, force: true }); process.exit(0) }, 3000)`], { stdio: ['ignore', 'pipe', 'inherit'] })
  await new Promise(r => halter.stdout.once('data', r))
  const ab = new AbortController(), ta = Date.now()
  setTimeout(() => ab.abort(), 400)
  const weg = await pruefeSpiel({ dist: DIST, slug: 'haeuserkampf', out: join(OUT, 'weg'), signal: ab.signal })
  check(weg.abgebrochen && Date.now() - ta < 2000 && !existsSync(join(OUT, 'weg', 'bericht.json')), `Abbruch beim Warten auf das Lock: „${weg.abgebrochen}“`)

  const a = Date.now(), dir = join(OUT, 'haeuserkampf')
  const b = await pruefeSpiel({ dist: DIST, slug: 'haeuserkampf', tiefe: 'voll', out: dir, maxSchritte: 6000 })
  const gewartet = (Date.now() - a) / 1000 - b.secs
  check(gewartet >= 1.5, `Lock eines anderen Prozesses verzögert die Prüfung (${gewartet.toFixed(1)} s gewartet)`)
  console.log(`  haeuserkampf voll: ${b.secs} s, Bot ${JSON.stringify(b.bot)}, Bilder ${b.bilder.map(x => x.datei).join(', ')}`)
  check(b.start.ok && !b.abgebrochen && !b.fehler, `voll: Start ok, ohne Abbruch (${b.start.fehler || b.abgebrochen || b.fehler || 'ok'})`)
  check(b.bot?.fahrer === 'foot' && b.bot.grund === 'sieg' && b.bot.schritte > 0 && b.bot.schrittMs && b.bot.mission === 'm1', `voll: Bot fährt (${b.bot?.fahrer}, ${b.bot?.grund}, ${b.bot?.schritte} Schritte, Mission ${b.bot?.mission})`)
  check(b.fakten?.shell?.menue === true && b.fakten.shell.pause && b.fakten.shell.musik && b.fakten.shell.speicher && b.fakten.shell.ergebnisSchirm, `voll: Rahmen ${JSON.stringify(b.fakten?.shell)}`)
  check(b.fakten?.umfang?.art === 'missionen' && b.fakten.umfang.n === 6, `voll: Umfang ${JSON.stringify(b.fakten?.umfang)}`)
  check(b.fakten?.zielTypen?.length >= 2, `voll: Zieltypen ${b.fakten?.zielTypen?.join(', ')}`)
  check(b.fakten?.himmel === true && b.fakten.licht === true, 'voll: Himmel und Licht')
  for (const n of ['realistisch', 'retro']) check(groesse(dir, n + '.jpg') > 5000 && b.pixel[n]?.sd > 8, `voll: ${n}.jpg (${Math.round(groesse(dir, n + '.jpg') / 1024)} KB, sd ${b.pixel[n]?.sd})`)
  check(groesse(dir, 'ende.jpg') > 5000 && b.pixel.ende?.sd > 8, 'voll: ende.jpg (Endstand nach dem Sieg)')
  check(b.bilder.some(x => x.name === 'mitte') && groesse(dir, 'mitte.jpg') > 5000, 'voll: mitte.jpg (Bild während des Bot-Laufs)')
  check(b.steuerung.length > 0 && b.steuerung.filter(s => s.required).every(s => s.ok), `voll: Pflicht-Steuerung ok (${b.steuerung.map(s => s.text).join('; ')})`)
  check(b.secs < 360, `voll: Dauer ${b.secs} s (unter 360 s)`)
  check(!existsSync(LOCK), 'Lock danach frei')
}

rmSync(OUT, { recursive: true, force: true })
const s = (Date.now() - t0) / 1000
check(s < 360, `Gesamtdauer ${s.toFixed(0)} s (unter 6 min)`)
console.log(fail ? `\n${fail} FEHLER` : '\nSPIELPRÜFUNG GRÜN')
process.exit(fail ? 1 : 0)
