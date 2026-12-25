// F8 im laufenden Spiel: Das Spiel läuft aus einer eigenen Kopie, Unity baut daneben den neuen Stand, danach lädt das Spiel neu.
// Austausch über Dateien im Ordner hinter „-hubWunsch“ (Gegenstück: Assets/Basis/Hub/Runtime/HubWunsch.cs):
//   Spiel → Hub: da.json (kann F8), wunsch-<id>.json/.jpg, weiter.json (Spielverlauf), neustart.json (bin gleich zu, starte mich neu),
//                welt-antwort.json { zeit, gefunden, meldungen } (welt.json angewendet)
//   Hub → Spiel: stand.json { zeit (Lebenszeichen), lage: ruhe|arbeit|fehler|fertig, text, auftrag, seit, wartend, neu, rest (nur übrige Szenen neu) }
// Ohne Bau wirken werte.json (Regler) und welt.json (Licht und Dinge): Der Hub legt sie neben das laufende Programm, das Spiel liest sie neu.
import { existsSync, readFileSync, readdirSync, writeFileSync, mkdirSync, rmSync, statSync, linkSync, copyFileSync, renameSync } from 'node:fs'
import { join, dirname, basename } from 'node:path'
import { PROJEKT } from './projekt.mjs'

const KOPIEN = PROJEKT + '/Builds/.laeuft'
const json = f => { try { return JSON.parse(readFileSync(f, 'utf8')) } catch { return null } }
const schreibe = (f, v) => { writeFileSync(f + '.neu', JSON.stringify(v)); renameSync(f + '.neu', f) }
const lebt = pid => { if (!Number.isInteger(pid) || pid < 2) return false; try { process.kill(pid, 0); return true } catch (e) { return e.code === 'EPERM' } }
const cmd = pid => { try { return readFileSync(`/proc/${pid}/cmdline`, 'utf8') } catch { return null } }
const mtime = f => { try { return statSync(f).mtimeMs } catch { return 0 } }

// ---------- Kopie zum Spielen ----------
// Feste Verknüpfungen statt echter Kopien: kostet keinen Platz und keine Zeit. Geht das nicht (andere Platte), wird kopiert.
function spiegle(von, nach) {
  mkdirSync(nach, { recursive: true })
  for (const e of readdirSync(von, { withFileTypes: true })) {
    const a = join(von, e.name), b = join(nach, e.name)
    if (e.isDirectory()) { if (!/_DoNotShip$|_BackUpThisFolder/.test(e.name)) spiegle(a, b) }
    else if (e.isFile()) try { linkSync(a, b) } catch { copyFileSync(a, b) }
  }
}
// → { ordner, programm }. Liegt das Programm nicht in einem eigenen Ordner, null: dann startet es wie früher direkt.
export function laufKopie(root, s) {
  // Wird gerade gebaut, liegt der letzte ganze Stand daneben
  const quelle = existsSync(beiseite(s)) ? beiseite(s) : dirname(s.programm)
  if (!eigenerOrdner(s)) return null
  const ordner = join(root, KOPIEN, s.slug + '-' + Date.now().toString(36))
  try {
    spiegle(quelle, ordner)
    // Manche Spiele liefern werte.json nicht mit, dann kämen geänderte Werte nie an
    if (!existsSync(join(ordner, 'werte.json')) && existsSync(join(s.ordner, 'werte.json'))) copyFileSync(join(s.ordner, 'werte.json'), join(ordner, 'werte.json'))
    legWelt(s, ordner)
    return { ordner, programm: join(ordner, basename(s.programm)) }
  } catch (e) { console.error('Kopie zum Spielen', e.message); rmSync(ordner, { recursive: true, force: true }); return null }
}
// lauf = { pid, id, dir, am, restAm }: Damit übernimmt ein neu gestarteter Dienst das laufende Spiel
export const merkeLauf = (kopie, lauf) => schreibe(join(kopie.ordner, 'lauf.json'), lauf)
const kopien = root => { try { return readdirSync(join(root, KOPIEN)).map(n => ({ name: n, ordner: join(root, KOPIEN, n) })) } catch { return [] } }
// Läuft das Spiel aus dieser Kopie noch? Die Nummer kann nach dessen Ende an ein fremdes Programm gehen, darum auch den Aufruf ansehen.
export function kopieLebt(ordner, pid = json(join(ordner, 'lauf.json'))?.pid) { if (!lebt(pid)) return false; const c = cmd(pid); return !c || c.includes(basename(ordner)) }
// Laufende Spiele → [{ ordner, pid, id, dir, am, restAm }]
export const laufende = root => kopien(root).filter(k => kopieLebt(k.ordner)).map(k => ({ ...json(join(k.ordner, 'lauf.json')), ordner: k.ordner }))
// Wird gerade gespielt? Auch aus einem anderen Prozess (hub.mjs) zu sehen. Ohne slug: irgendein Spiel
export const wirdGespielt = (root, slug = null) => kopien(root).some(k => (!slug || k.name.replace(/-[a-z0-9]+$/, '') === slug) && kopieLebt(k.ordner))
export function raeumeKopien(root) { for (const k of kopien(root)) if (!kopieLebt(k.ordner)) rmSync(k.ordner, { recursive: true, force: true }) }

// ---------- Bauen, während gespielt wird ----------
// Unity schreibt Dateien an Ort und Stelle neu, das träfe über die Verknüpfungen auch das laufende Spiel, und ein abgebrochener Bau ließe ein
// halbes Programm zurück. Darum den alten Stand immer beiseite legen und in einen leeren Ordner bauen. → fertig(ok): bei Erfolg weg damit, sonst zurück.
function beiseite(s) { return dirname(s.programm) + '.vorher' }
// Liegt das Programm in einem Ordner nur für dieses Spiel?
export function eigenerOrdner(s) { return !['Build', 'Builds'].includes(basename(dirname(s.programm))) }
export const nebenanGebaut = s => existsSync(beiseite(s))
export function holeZurueck(s) {
  const alt = beiseite(s)
  if (!existsSync(alt)) return
  rmSync(dirname(s.programm), { recursive: true, force: true })
  renameSync(alt, dirname(s.programm))
}
export function machPlatz(s) {
  if (!eigenerOrdner(s)) return () => { }
  holeZurueck(s) // Rest eines abgebrochenen Baus
  if (!existsSync(s.programm)) return ok => { if (!ok) rmSync(s.programm, { force: true }) } // allererster Bau: kein halbes Programm liegen lassen
  renameSync(dirname(s.programm), beiseite(s))
  return ok => { if (ok) rmSync(beiseite(s), { recursive: true, force: true }); else holeZurueck(s) }
}
// Das startbare Programm, auch während daneben gebaut wird → Pfad oder null
export const programmPfad = s => (nebenanGebaut(s) ? [join(beiseite(s), basename(s.programm))] : [s.programm]).find(f => existsSync(f)) || null

// ---------- Austausch mit dem Spiel ----------
export function neuerAustausch(dir, { weiter = false } = {}) {
  mkdirSync(dir, { recursive: true })
  for (const n of readdirSync(dir)) if (!(weiter && n === 'weiter.json')) rmSync(join(dir, n), { recursive: true, force: true })
  return dir
}
export const kannF8 = dir => existsSync(join(dir, 'da.json'))
export const willNeustart = dir => json(join(dir, 'neustart.json'))
export const schreibeStand = (dir, st) => schreibe(join(dir, 'stand.json'), { zeit: Date.now(), lage: 'ruhe', text: '', auftrag: '', seit: 0, wartend: 0, neu: false, rest: false, ...st })

const zahl = v => (Number.isFinite(v) ? Math.round(v * 100) / 100 : 0)
const punkt = p => ({ x: zahl(p?.x), y: zahl(p?.y), z: zahl(p?.z) })
const kurz = (t, n) => String(t ?? '').replace(/[\u0000-\u001f\u007f]+/g, ' ').trim().slice(0, n)
const prozent = v => Math.min(100, Math.max(0, Math.round(zahl(v))))
const ding = d => ({ pfad: kurz(d?.pfad, 160), ort: punkt(d?.ort), gross: punkt(d?.gross), weit: zahl(d?.weit), bild: { x: prozent(d?.bild?.x), y: prozent(d?.bild?.y) } })
// Neue Wünsche abholen (und löschen) → [{ text, bild: data-URL|null, stelle: {szene, ort, blick, vorn, dinge} }]
export function holeWuensche(dir) {
  let namen; try { namen = readdirSync(dir).filter(n => /^wunsch-\d{14}-[0-9a-f]{6}\.json$/.test(n)).sort() } catch { return [] }
  return namen.map(n => {
    const f = join(dir, n), foto = f.replace(/json$/, 'jpg'), w = json(f)
    let bild = null
    try { const b = readFileSync(foto); if (b.length > 100 && b.length < 4e6) bild = 'data:image/jpeg;base64,' + b.toString('base64') } catch { }
    rmSync(f, { force: true }); rmSync(foto, { force: true })
    const text = typeof w?.text === 'string' ? w.text.trim().slice(0, 4000) : ''
    return text && { text, bild, stelle: { szene: kurz(w.szene, 80), ort: punkt(w.ort), blick: punkt(w.blick), vorn: (Array.isArray(w.vorn) ? w.vorn : []).slice(0, 6).map(x => kurz(x, 120)).filter(Boolean),
      dinge: (Array.isArray(w.dinge) ? w.dinge : []).slice(0, 40).map(ding).filter(d => d.pfad) } }
  }).filter(Boolean)
}

// ---------- Werte live ----------
const REGLER = f => { const m = new Map(); for (const r of json(f)?.regler || []) if (typeof r?.key === 'string') m.set(r.key, r.wert); return m }
// Beobachtet werte.json des Spiels. geaendert() → [{key, wert}] seit dem letzten Mal. kopie = Ordner eines übernommenen Spiels: Dort steht, was es schon kennt
export function werteWache(s, kopie = null) {
  const f = join(s.ordner, 'werte.json')
  let am = kopie ? 0 : mtime(f), alt = REGLER(kopie ? join(kopie, 'werte.json') : f)
  return {
    geaendert() {
      const jetzt = mtime(f); if (jetzt === am) return []
      const neu = REGLER(f); if (!neu.size) return [] // gerade halb geschrieben
      const l = [...neu].filter(([k, w]) => alt.get(k) !== w).map(([key, wert]) => ({ key, wert }))
      am = jetzt; alt = neu
      return l
    },
  }
}
// Werte in die werte.json neben dem laufenden Programm (liste „regler“) oder in die Hub-Datei (liste „werte“) eintragen
export function setzeWerte(f, werte, liste = 'regler') {
  const j = json(f) || {}, l = Array.isArray(j[liste]) ? j[liste] : []
  for (const { key, wert } of werte) { const r = l.find(x => x?.key === key); if (r) r.wert = wert; else l.push({ key, wert }) }
  schreibe(f, { ...j, [liste]: l })
}

// ---------- Licht und Dinge live (welt.json) ----------
const weltDatei = s => join(s.ordner, 'welt.json')
// → { da, ok, fehler }: Ist die welt.json des Spiels lesbar?
export function pruefeWelt(s) {
  let t; try { t = readFileSync(weltDatei(s), 'utf8') } catch { return { da: false, ok: true } }
  try { const j = JSON.parse(t); return j && typeof j === 'object' && !Array.isArray(j) ? { da: true, ok: true } : { da: true, ok: false, fehler: 'Außen muss ein Objekt { … } stehen.' } } catch (e) { return { da: true, ok: false, fehler: e.message } }
}
// welt.json neben ein Programm legen, immer als eigene Datei (eine feste Verknüpfung träfe auch den Bau). Kaputt oder halb geschrieben → false, die alte bleibt
export function legWelt(s, ordner) {
  if (!eigenerOrdner(s)) return true
  const p = pruefeWelt(s), ziel = join(ordner, 'welt.json')
  if (!p.ok) return false
  if (!p.da) { rmSync(ziel, { force: true }); return true }
  rmSync(ziel + '.neu', { force: true }); copyFileSync(weltDatei(s), ziel + '.neu'); renameSync(ziel + '.neu', ziel)
  return true
}
// uebertrage(): neue Fassung ins laufende Spiel. frisch = die Kopie hat den jetzigen Stand schon
export function weltWache(s, ordner, frisch = true) {
  let am = frisch ? mtime(weltDatei(s)) : -1
  return { uebertrage() { const jetzt = mtime(weltDatei(s)); if (jetzt !== am && legWelt(s, ordner)) am = jetzt } }
}
// Antwort des Spiels auf die jetzige welt.json → { gefunden, meldungen } oder null
export function weltAntwort(s, dir) {
  const a = json(join(dir, 'welt-antwort.json'))
  return a && a.zeit >= mtime(weltDatei(s)) ? { gefunden: Math.max(0, Math.round(zahl(a.gefunden))), meldungen: (Array.isArray(a.meldungen) ? a.meldungen : []).slice(0, 40).map(x => kurz(x, 300)).filter(Boolean) } : null
}
