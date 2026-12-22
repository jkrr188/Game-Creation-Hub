// Selbsttest: Fällt der Prüf-Browser aus (startet nicht, stürzt ab, Grafik geht nicht), ist das kein Mangel des Spiels.
// Ohne echten Browser: tests/fixtures/fake-electron.mjs spielt Electron.
import { mkdtempSync, mkdirSync, writeFileSync, readFileSync, rmSync, existsSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { tmpdir } from 'node:os'
import { pruefeSpiel } from '../tools/spielpruefung.mjs'
import { grafikStufen, starteBrowser } from '../tools/probespiel-kern.mjs'
import { bewerte } from '../tools/checkliste.mjs'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const tmp = mkdtempSync(join(tmpdir(), 'pruef-ausfall-')), dist = join(tmp, 'dist')
mkdirSync(dist); writeFileSync(join(dist, 'index.html'), '<!doctype html>')
const log = join(tmp, 'log')
const env = (fake, extra = {}) => ({ ...process.env, SPIELWERK_PRUEF_TREIBER: 'electron', SPIELWERK_PRUEF_ELECTRON: resolve('tests/fixtures/fake-electron.mjs'), SPIELWERK_PRUEF_GPU: '', SPIELWERK_GPU_FLAGS: '', SPIELWERK_STATE: join(tmp, 'state'), DISPLAY: ':9', FAKE_ELECTRON: fake, FAKE_LOG: log, ...extra })
const stufen = () => { const s = existsSync(log) ? readFileSync(log, 'utf8').trim().split('\n') : []; rmSync(log, { force: true }); return s.map(z => z.split(' ')) }
const lebt = pid => { try { process.kill(Number(pid), 0); return true } catch { return false } }
let nr = 0
const pruefe = (fake, o = {}) => pruefeSpiel({ dist, slug: 'rallye', out: join(tmp, 'out' + ++nr), env: env(fake, o.env), ...o.opt })
try {
  // ---------- Grafik-Stufen ----------
  check(grafikStufen('electron', env('')).join() === 'full,safe,aus' && grafikStufen('electron', env('', { SPIELWERK_PRUEF_GPU: '0' })).join() === 'aus' && grafikStufen('playwright').length === 1, 'Stufen: voll → sicher → Software; SPIELWERK_PRUEF_GPU=0 nur Software')
  mkdirSync(join(tmp, 'state'), { recursive: true })
  const electron = JSON.parse(readFileSync('node_modules/electron/package.json', 'utf8')).version
  writeFileSync(join(tmp, 'state', 'app-gpu.json'), JSON.stringify({ safe: true, at: Date.now(), electron }))
  check(grafikStufen('electron', env('')).join() === 'safe,aus', 'Die App lief nach einem GPU-Absturz sicher → die Prüfung fängt auch dort an')
  rmSync(join(tmp, 'state', 'app-gpu.json'))

  // ---------- Browser geht nie ----------
  let b = await pruefe('full=start,safe=start,aus=start')
  let l = stufen()
  check(b.verfuegbar === false && /GPU process launch failed/.test(b.grund) && l.map(x => x[0]).join() === 'full,safe,aus', `Startet in keiner Stufe → Prüfung ging nicht (${b.grund})`)
  const cl = bewerte(b, { slug: 'rallye' })
  check(cl.verfuegbar === false && cl.punkte.find(p => p.id === 'laeuft.startet').ok === null, 'Checkliste: „Startet“ ist nicht gemessen, nicht rot')
  b = await pruefe('full=laden,safe=laden,aus=grafik')
  check(b.verfuegbar === false && /Grafik des Prüf-Browsers/.test(b.grund) && stufen().length === 3, `Absturz beim Laden, dann kein WebGL → Prüfung ging nicht (${b.grund})`)

  // ---------- Echter Fehler des Spiels in der sicheren Stufe ----------
  b = await pruefe('full=laden,safe=spielfehler,aus=start')
  l = stufen()
  check(b.verfuegbar === true && b.start.ok === false && /TypeError: kaputt/.test(b.start.fehler) && /^full: /.test(b.stufeVorher) && l.map(x => x[0]).join() === 'full,safe', `Sichere Stufe geht: der Fehler des Spiels steht im Bericht (${b.start.fehler?.split('\n')[0]})`)
  b = await pruefe('full=start,safe=spielfehler')
  check(stufen().map(x => x[0]).join() === 'safe', 'Die nächste Prüfung beginnt gleich mit der Stufe, die ging')

  // ---------- Stopp und Zeitgrenze, während Electron startet ----------
  const ac = new AbortController(), t0 = Date.now()
  setTimeout(() => ac.abort(), 600)
  b = await pruefe('safe=stumm', { opt: { signal: ac.signal } })
  l = stufen()
  check(b.abgebrochen === 'abgebrochen' && Date.now() - t0 < 12000 && l.length === 1 && !lebt(l[0][1]), `Stopp beim Start: kein Prozess bleibt übrig (${((Date.now() - t0) / 1000).toFixed(1)} s)`)
  b = await pruefe('safe=stumm', { opt: { timeoutMs: 700 } })
  l = stufen()
  check(b.verfuegbar === false && /Zeitgrenze/.test(b.grund) && !lebt(l[0][1]), `Zeitgrenze vor dem Laden: Prüfung ging nicht (${b.grund})`)
  let warf = null
  try { await starteBrowser({ treiber: 'electron', env: env('aus=start', { SPIELWERK_PRUEF_GPU: '0' }) }) } catch (e) { warf = e }
  check(warf?.browser === true && /kein Prüf-Browser/.test(warf.message) && stufen()[0][0] === 'aus', 'starteBrowser: Startfehler ist als Browser-Fehler markiert')
} finally { rmSync(tmp, { recursive: true, force: true }) }
console.log(fail ? `\n${fail} FEHLER` : '\nALLES GRÜN'); process.exit(fail ? 1 : 0)
