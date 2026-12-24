// Spielprüfung im Dienst: öffnet ein gebautes dist/hub, prüft ein Spiel kurz oder voll, legt Bilder als Dateien ab und
// schreibt bericht.json (Format: Etappe-2-Plan §2.8). Grundlage für Pipeline, Fertig-Checkliste und Messlatte.
//
//   import { pruefeSpiel, verfuegbar } from './spielpruefung.mjs'
//   const bericht = await pruefeSpiel({ dist: 'dist/hub', slug: 'haeuserkampf', tiefe: 'voll', out: '.spielwerk/laeufe/x/pruefung' })
//
// kurz: laden, Startbild, Fakten, Steuerungs-Kurztest (__hub.checkStart), 240 Schritte vorwärts, Spielbild, Pixel-Statistik.
// voll: dazu der Bot (falls es für die Laufzeit einen Fahrer gibt), Bilder Mitte (Spiel-Canvas während des Bot-Laufs) und
// Ende (Endstand nach Sieg/Niederlage), dann die Looks Realistisch + Retro.
// Höchstens eine Prüfung zur Zeit – auch über Prozesse hinweg (nacheinander). Fakten und Pixel rechnen Funktionen aus
// tools/pruef-seite.mjs in der Seite; die Prüfung spricht nur über das seite-Objekt aus probespiel-kern.mjs (treiber-neutral).
import { mkdirSync, writeFileSync, readFileSync, rmSync, statSync, renameSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { tmpdir } from 'node:os'
import { serviereDist, treiberLage, starteBrowser, grafikStufen, browserFehler, oeffneSpiel, probeLauf } from './probespiel-kern.mjs'
import { FAKTEN_FN, PIXEL_FN } from './pruef-seite.mjs'

const ZEIT = { kurz: 150000, voll: 360000 } // harte Grenzen je Tiefe (ms)
const SCHRITTE_KURZ = 240                   // 4 s Spielzeit mit Eingabe vorwärts
const MAX_SCHRITTE_BOT = 14400              // 4 min Spielzeit (Häuserkampf m4 braucht 10 800)
const LOCK_ALT_MS = 10 * 60 * 1000          // ein Lock, älter als 10 min, gilt als verwaist
const FEHLER_MAX = 10, FEHLER_LAENGE = 300
const ENDEN = ['sieg', 'tod', 'gescheitert'] // Bot-Gründe mit echtem Spielende (sonst baut der Hub das Spiel gleich neu)
const STILE = [['realistisch', 'realistic'], ['retro', 'retro']] // Bildname, Schlüssel in src/kit/styles.js

// ---------- Verfügbarkeit ----------
// Playwright (wenn installiert) oder das Electron der App (Jonis Rechner); SPIELWERK_PRUEF_TREIBER erzwingt einen.
export function verfuegbar(env = process.env) {
  const { ok, treiber, grund } = treiberLage(env)
  return { ok, treiber, grund }
}

// ---------- Eine Prüfung zur Zeit ----------
// In diesem Prozess: Warteschlange. Zwischen Prozessen (Hub-Dienst, Messlatte, Tests): Lock-Verzeichnis im Temp-Ordner,
// mkdir ist atomar, darin die pid. Verwaist (pid tot oder älter als 10 min) → übernehmen. Warten im 1-s-Takt.
export const LOCK = join(tmpdir(), 'spielwerk-pruefung.lock')
let kette = Promise.resolve()

const abbruchFehler = () => Object.assign(new Error('Prüfung abgebrochen.'), { name: 'AbortError' })
const lebt = pid => { try { process.kill(pid, 0); return true } catch (e) { return e.code === 'EPERM' } }
const lockPid = () => { try { return Number(readFileSync(join(LOCK, 'pid'), 'utf8')) || null } catch { return null } }
const warte = (ms, signal) => new Promise((ok, fehler) => {
  if (signal?.aborted) return fehler(abbruchFehler())
  const t = setTimeout(() => { signal?.removeEventListener('abort', ab); ok() }, ms)
  const ab = () => { clearTimeout(t); fehler(abbruchFehler()) }
  signal?.addEventListener('abort', ab, { once: true })
})

function verwaist() {
  let alter
  try { alter = Date.now() - statSync(LOCK).mtimeMs } catch { return false } // schon weg: neu versuchen
  const pid = lockPid()
  if (alter > LOCK_ALT_MS) return true
  if (pid == null) return alter > 5000 // angelegt, aber die pid fehlt noch → kurz Zeit lassen
  return !lebt(pid)
}

async function holeLock(signal) {
  for (;;) {
    if (signal?.aborted) throw abbruchFehler()
    try {
      mkdirSync(LOCK)
      writeFileSync(join(LOCK, 'pid'), String(process.pid))
      return
    } catch (e) { if (e.code !== 'EEXIST') throw e }
    if (verwaist()) {
      // Wegschieben ist atomar: von zwei Wartenden übernimmt nur einer
      const weg = `${LOCK}.alt-${process.pid}-${Date.now()}`
      try { renameSync(LOCK, weg); rmSync(weg, { recursive: true, force: true }) } catch { }
      continue
    }
    await warte(1000, signal)
  }
}
function gibLockFrei() {
  if (lockPid() === process.pid) rmSync(LOCK, { recursive: true, force: true })
}

// fn läuft erst, wenn keine andere Prüfung läuft (hier oder in einem anderen Prozess). signal bricht das Warten ab.
export function nacheinander(fn, { signal } = {}) {
  const lauf = kette.then(async () => {
    await holeLock(signal)
    try { return await fn() } finally { gibLockFrei() }
  })
  kette = lauf.catch(() => { })
  return lauf
}

// ---------- Prüfung ----------
const kuerze = t => { const s = String(t ?? ''); return s.length > FEHLER_LAENGE ? s.slice(0, FEHLER_LAENGE - 1) + '…' : s }
const kuerzeListe = l => l.slice(0, FEHLER_MAX).map(kuerze)

// → bericht (Plan §2.8); schreibt out/bericht.json und out/*.jpg. Wirft nicht: Fehler stehen im Bericht.
// maxSchritte: Grenze für den Bot (nur voll; Tests nehmen weniger), env: für Tests (SPIELWERK_PRUEF_TREIBER)
export async function pruefeSpiel({ dist = 'dist/hub', slug, tiefe = 'kurz', out, timeoutMs, signal, mission, maxSchritte = MAX_SCHRITTE_BOT, env = process.env } = {}) {
  if (!slug) throw new Error('pruefeSpiel: slug fehlt.')
  if (!out) throw new Error('pruefeSpiel: out fehlt.')
  if (tiefe !== 'kurz' && tiefe !== 'voll') throw new Error(`pruefeSpiel: tiefe ist kurz oder voll, nicht „${tiefe}“.`)
  const v = verfuegbar(env)
  if (!v.ok) return { version: 1, verfuegbar: false, grund: v.grund, slug, tiefe }
  try {
    return await nacheinander(() => mitGrenze({ dist, slug, tiefe, out, timeoutMs: timeoutMs ?? ZEIT[tiefe], signal, mission, maxSchritte, treiber: v.treiber, env }), { signal })
  } catch (e) {
    if (e?.name !== 'AbortError') throw e
    return { version: 1, verfuegbar: true, slug, tiefe, treiber: v.treiber, abgebrochen: 'abgebrochen, bevor die Prüfung begann' }
  }
}

// Harte Zeitgrenze und Abbruch: der Browser wird geschlossen, der bisherige Bericht trotzdem geschrieben.
async function mitGrenze(o) {
  mkdirSync(o.out, { recursive: true })
  const t0 = Date.now()
  const bericht = leererBericht(o)
  const stand = { browser: null, srv: null, seite: null, ende: false, ac: new AbortController() }
  const raeume = async () => {
    if (stand.seite) bericht.seitenFehler = kuerzeListe(stand.seite.fehler)
    const { seite, browser, srv } = stand
    stand.seite = stand.browser = stand.srv = null
    await seite?.schliessen(); await browser?.schliessen(); await srv?.close()
  }
  const schluss = async () => { stand.ende = true; stand.ac.abort(); await raeume() }
  let uhr, abHoerer
  const grenze = new Promise(ok => {
    uhr = setTimeout(() => ok(`Zeitgrenze ${Math.round(o.timeoutMs / 1000)} s überschritten`), o.timeoutMs)
    abHoerer = () => ok('abgebrochen')
    if (o.signal?.aborted) abHoerer(); else o.signal?.addEventListener('abort', abHoerer, { once: true })
  })
  const arbeit = mitStufen(o, bericht, stand, raeume)
  try {
    const grund = await Promise.race([arbeit.then(() => null), grenze])
    if (grund) {
      bericht.abgebrochen = grund
      // Nicht einmal geladen und kein Fehler der Seite: über das Spiel ist nichts bekannt
      const geladen = bericht.start.ok || !!bericht.start.fehler
      await schluss()
      await Promise.race([arbeit.catch(() => { }), new Promise(r => setTimeout(r, 5000))]) // läuft gleich ins Leere
      if (!geladen) Object.assign(bericht, { verfuegbar: false, grund: grund + ', bevor das Spiel geladen war.' })
    }
  } catch (e) {
    // Der Prüf-Browser ging in keiner Grafik-Stufe: das ist kein Mangel des Spiels
    if (e?.browser) Object.assign(bericht, { verfuegbar: false, grund: kuerze(e.message) })
    else if (!bericht.start.ok) bericht.start.fehler = kuerze(e?.message || e)
    else bericht.fehler = kuerze(e?.message || e)
  } finally {
    clearTimeout(uhr); o.signal?.removeEventListener('abort', abHoerer)
    if (!stand.ende) await schluss()
    bericht.secs = Math.round((Date.now() - t0) / 100) / 10
    writeFileSync(join(o.out, 'bericht.json'), JSON.stringify(bericht, null, 2))
  }
  return bericht
}

const leererBericht = o => ({ version: 1, verfuegbar: true, slug: o.slug, tiefe: o.tiefe, secs: 0, treiber: o.treiber,
  start: { ok: false, fehler: null, titel: null, laufzeit: null, ladeSek: null }, seitenFehler: [], spielFehler: [],
  pixel: {}, steuerung: [], bot: null, zeichnen: null, fakten: null, bilder: [] })

// Stürzt der Prüf-Browser ab oder kommt er nicht hoch, noch einmal mit der nächst sichereren Grafik-Stufe.
// Die Stufe, die ging, gilt für die nächsten Prüfungen dieses Dienstes (nicht jedes Mal erneut abstürzen).
let gemerkt = null
async function mitStufen(o, bericht, stand, raeume) {
  let stufen = grafikStufen(o.treiber, o.env)
  if (gemerkt && stufen.includes(gemerkt)) stufen = stufen.slice(stufen.indexOf(gemerkt))
  for (let i = 0; ; i++) {
    const letzte = i === stufen.length - 1
    try {
      await pruefe({ ...o, stufe: stufen[i], ladeMs: letzte ? 120000 : 45000 }, bericht, stand)
      if (stufen[i] && i > 0) gemerkt = stufen[i]
      return
    } catch (e) {
      if (!e?.browser || letzte || stand.ende) throw e
      await raeume()
      Object.assign(bericht, leererBericht(o), { stufeVorher: `${stufen[i]}: ${kuerze(e.message)}` })
    }
  }
}

const GRAFIK_FEHLER = /webgl|webgpu|gpu ?(device|adapter|prozess|process)|context (lost|could not)|GPUDevice/i
async function pruefe({ dist, slug, tiefe, out, mission, maxSchritte, treiber, env, stufe, ladeMs }, bericht, stand) {
  const lebendig = () => { if (stand.ende) throw new Error('Prüfung beendet.') }
  const t0 = Date.now()
  // Zeitgrenze oder Stopp, während etwas startet: was danach noch hochkommt, gleich wieder schließen
  const nimm = async (feld, versprechen) => {
    const x = await versprechen
    if (stand.ende) { await (x.schliessen || x.close)(); lebendig() }
    return stand[feld] = x
  }
  await nimm('srv', serviereDist(resolve(dist)))
  await nimm('browser', starteBrowser({ treiber, env, stufe: stufe || undefined, signal: stand.ac.signal }))
  await nimm('seite', oeffneSpiel(stand.browser, stand.srv.url, slug, { timeoutMs: ladeMs }))
  const seite = stand.seite
  bericht.start.ladeSek = Math.round((Date.now() - t0) / 100) / 10

  // Laden: Fehler des Hubs, richtiges Spiel?
  const s = await seite.auswerten(() => {
    const H = window.__hub
    if (H.error) return { fehler: String(H.error) }
    H.manual = true // die Prüfung bestimmt jeden Schritt selbst
    return { slug: H.spec()?.slug, titel: H.gameDef()?.title || null, laufzeit: H.laufzeit ? H.laufzeit() : null }
  })
  const kopf = s.fehler?.split('\n')[0] // nur die Meldung: im Stapel darunter steht oft „WebGLRenderer“
  if (kopf && GRAFIK_FEHLER.test(kopf)) throw browserFehler('Die Grafik des Prüf-Browsers geht nicht: ' + kopf)
  if (s.fehler) { bericht.start.fehler = kuerze('Der Hub startet nicht: ' + s.fehler); return }
  if (s.slug !== slug) { bericht.start.fehler = `Das Spiel „${slug}“ gibt es im Hub nicht (geladen wurde ${s.slug}).`; return }
  Object.assign(bericht.start, { ok: true, titel: s.titel, laufzeit: s.laufzeit })

  const bild = async (name, fertig = null) => {
    lebendig()
    const buf = fertig || await seite.bild(), datei = name + '.jpg'
    writeFileSync(join(out, datei), buf)
    bericht.bilder.push({ name, datei })
    try { bericht.pixel[name] = await seite.auswerten(PIXEL_FN, 'data:image/jpeg;base64,' + buf.toString('base64')) } catch { bericht.pixel[name] = null }
  }

  // Fehler, die das Spiel selbst meldet (__hub.errors, Bot): gesammelt, ohne Doppelte, gekürzt
  const merkeFehler = liste => {
    for (const f of Array.isArray(liste) ? liste : []) {
      const e = { hook: kuerze(f?.hook), msg: kuerze(f?.msg) }
      if (bericht.spielFehler.length < FEHLER_MAX && !bericht.spielFehler.some(x => x.hook === e.hook && x.msg === e.msg)) bericht.spielFehler.push(e)
    }
  }
  const spielFehler = async () => merkeFehler(await seite.auswerten(() => window.__hub.errors()))

  await bild('start')
  bericht.fakten = await seite.auswerten(FAKTEN_FN)
  try { bericht.steuerung = await seite.auswerten(() => window.__hub.checkStart()) } catch (e) { bericht.steuerung = [{ text: kuerze('Kurztest ging nicht: ' + (e?.message || e)), ok: false, required: true }] }
  lebendig()
  await seite.auswerten(([n, laufzeit]) => {
    const fahren = ['car', 'moto', 'trail', 'rally'].includes(laufzeit)
    window.__hub.game()?.moto?.skipStart?.() // wie der Kurztest: Motocross wartet sonst am Startgatter
    window.__hub.stepFrames(n, fahren ? { throttle: 1 } : { moveY: 1 })
  }, [SCHRITTE_KURZ, s.laufzeit])
  // Spielbild so, wie Joni es sieht: mit Grafikkarte auf Hoch (die Messwerte darunter bleiben auf Niedrig)
  const schoen = async an => { if (stand.browser.gpu || env.SPIELWERK_PRUEF_BILD === 'hoch') await seite.auswerten(k => { const H = window.__hub; H.setTier(k); H.stepFrames(2) }, an ? 'high' : 'low') }
  await schoen(true)
  await bild('spiel')
  await schoen(false)
  await spielFehler() // nach einem Neustart (Bot) gehören die Fehler zu einem anderen Spiel – deshalb jetzt schon sammeln
  bericht.zeichnen = await seite.auswerten(() => { const d = window.__hub.drawInfo(); return { calls: d.calls, tris: d.tris } })

  if (tiefe === 'voll') {
    const ersteMission = bericht.fakten?.umfang?.art === 'missionen'
      ? await seite.auswerten(() => window.__hub.gameDef().kampagne.missionen[0]?.id ?? null) : null
    const b = await probeLauf(seite, {
      mission: mission || ersteMission, gott: true, maxSchritte,
      mitteSchritte: Math.min(1800, Math.round(maxSchritte / 2)), beiMitte: jpeg => bild('mitte', jpeg),
    })
    lebendig()
    if (b.abbruch) {
      if (!/Probespiel-Fahrer/.test(b.abbruch)) bericht.botFehler = kuerze(b.abbruch)
    } else {
      bericht.bot = { fahrer: s.laufzeit, ok: b.ok, grund: b.grund, schritte: b.schritte, simSek: Math.round(b.simSek * 10) / 10, schrittMs: b.schrittMs,
        versetzt: b.versetzt, stelle: b.stelle == null ? null : kuerze(b.stelle), mission: b.mission ?? null }
      bericht.zeichnen = { calls: b.calls, tris: b.tris }
      merkeFehler(b.fehler)
      // Endstand nur bei einem echten Ende; nach Zeit, Hänger oder Fehler hat der Hub das Spiel schon neu gebaut
      if (ENDEN.includes(b.grund)) {
        await bild('ende')
        // Die Looks vom Start der Mission, ohne Ende-Anzeigen davor: Spiel neu aufbauen (Kampagne: dieselbe Wahl wie vorher)
        await seite.auswerten(async () => { const H = window.__hub; if (H.shell) await H.neustart(H.shell.auswahl()); else await H.restart() })
      }
    }
    await schoen(true)
    for (const [name, key] of STILE) {
      const da = await seite.auswerten(async ([key]) => {
        const H = window.__hub
        if (!H.styles().includes(key) || !H.game()?.setStyle) return false
        H.game().setStyle(key)
        await new Promise(r => setTimeout(r, 1500)) // Himmel und Texturen des Stils laden nach
        H.stepFrames(30)
        return true
      }, [key])
      if (da) await bild(name); else bericht.pixel[name] = null
    }
  }
  await spielFehler()
}
